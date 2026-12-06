using ITF.CustomTiles;
using ITF.Entity;
using ITF.EventChannels;
using ITF.Navigation;
using ITF.Utilities;
using ITF.WorldObjects;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ITF.World
{
    [System.Serializable]
    public class Map
    {
        [SerializeField]
        Tilemap[] _tilemaps;
        Dictionary<string, Tilemap> tilemaps;
        public string pathfindingMapName;
        [SerializeField]
        public int maxCosts = 9999_9999;
        [SerializeField]
        public int defaultCost = 10;
        [SerializeField, Tooltip("From low to high")]
        public Vector2Int[] hierachies;

        [Space(20)]
        public int maxTraverse = 5_000;

        [Space(20)]
        [SerializeField] private Vector2Int mapChunkSize;
        [SerializeField] private MapChunk mapChunkPrefab;

        [Space(20)]
        [SerializeField] private RectEventChannelSO onCameraMoved;

        [Space(20)]
        public List<MapObject> mapObjectList = new();
        Dictionary<string, List<MapObject>> mapObjectDict = new();

        private Dictionary<Vector2, MapChunk> mapChunksDict = new();
        private Dictionary<Vector2Int, MapChunk> mapChunksCellDict = new(); // key: bottom left cell of the chunk
        private List<MapChunk> activeMapChunks = new();

        //Unit placeholders
        Dictionary<Vector2Int, List<UnitPlaceholder>> unitPlaceholdersInChunks = new();
        Dictionary<Character, UnitPlaceholder> unitPlaceholders = new();

        Tilemap pathfindingTilemap;
        public Tilemap PathfindingTilemap
        {
            get
            {
                if (pathfindingTilemap == null)
                {
                    if (!tilemaps.TryGetValue(pathfindingMapName, out pathfindingTilemap))
                    {
                        throw new Exception("Pathfinding map not found: " + pathfindingMapName);
                    }
                }
                return pathfindingTilemap;
            }
        }

        Task rebuildTask;
        PathFinder pathFinder;
        PathFinder pathFinderEightWay;

        /// <summary>
        /// Triggered after the map is built.
        /// </summary>
        public Action<Map> onBuilt;

        public void Init()
        {
            tilemaps = new Dictionary<string, Tilemap>();
            foreach (var tilemap in _tilemaps)
            {
                tilemaps.Add(tilemap.name, tilemap);
            }

            unitPlaceholders.Clear();
            unitPlaceholdersInChunks.Clear();
        }
        public void OnEnable()
        {
            onCameraMoved.OnEventRaised += UpdateMapChunks;
        }
        public void OnDisable()
        {
            onCameraMoved.OnEventRaised -= UpdateMapChunks;
        }
        public TileBase GetTileOnPathfingTilemap(Vector2Int index)
        {
            if (tilemaps.TryGetValue(pathfindingMapName, out Tilemap tilemap))
            {
                for(int z = tilemap.cellBounds.zMin; z < tilemap.cellBounds.zMax; z++)
                {
                    var tile = tilemap.GetTile(new Vector3Int(index.x, index.y, z));
                    if (tile != null)
                    {
                        return tile;
                    }
                }
            }
            return null;
        }

        public bool IsPassable(Vector2Int cell)
        {
            if(cell.x < 0 || cell.y < 0 || cell.x >= PathfindingTilemap.size.x || cell.y >= PathfindingTilemap.size.y)
            {
                return false;
            }
            return pathFinder.GetCost(cell) < maxCosts;
        }

        public bool GetNearestPassableCell(Vector2Int cell, RectInt range, out Vector2Int passableCell)
        {
            passableCell = cell;
            if (IsPassable(cell)) return true;

            List<Vector2Int> opening = new();
            List<Vector2Int> closed = new();
            closed.Add(cell);

            if(cell.y < range.yMax) opening.Add(cell + Vector2Int.up);
            if(cell.y > range.yMin) opening.Add(cell + Vector2Int.down);
            if(cell.x > range.xMin) opening.Add(cell + Vector2Int.left);
            if(cell.x < range.xMax) opening.Add(cell + Vector2Int.right);
            while(opening.Count > 0)
            {
                var current = opening[0];
                opening.RemoveAt(0);
                closed.Add(current);
                if (IsPassable(current))
                {
                    passableCell = current;
                    return true;
                }
                if (current.y < range.yMax && !closed.Contains(current + Vector2Int.up)) opening.Add(current + Vector2Int.up);
                if (current.y > range.yMin && !closed.Contains(current + Vector2Int.down)) opening.Add(current + Vector2Int.down);
                if (current.x > range.xMin && !closed.Contains(current + Vector2Int.left)) opening.Add(current + Vector2Int.left);
                if (current.x < range.xMax && !closed.Contains(current + Vector2Int.right)) opening.Add(current + Vector2Int.right);
            }

            return false;
        }

        public bool GetNearestEmptyCell(Vector2Int cell, out Vector2Int emptyCell)
        {
            var range = pathfindingTilemap.cellBounds;
            return GetNearestEmptyCell(cell, new((Vector2Int)range.min, (Vector2Int)range.size), out emptyCell);
        }

        /// <summary>
        /// Get the nearest empty cell (passable and no character) from the given cell within the range.
        /// </summary>
        /// <param name="cell"></param>
        /// <param name="range"></param>
        /// <param name="emptyCell"></param>
        /// <returns></returns>
        public bool GetNearestEmptyCell(Vector2Int cell, RectInt range, out Vector2Int emptyCell)
        {
            emptyCell = cell;
            if(range.Contains(cell) == false) return false;
            if (pathFinder.GetCost(cell) == defaultCost && GetCharacterAt(cell) == null) return true;
            List<Vector2Int> opening = new();
            List<Vector2Int> closed = new()
            {
                cell
            };
            Dictionary<MapChunk, List<Vector2Int>> chunkCellsDict = new();
            if (cell.y < range.yMax) opening.Add(cell + Vector2Int.up);
            if (cell.y > range.yMin) opening.Add(cell + Vector2Int.down);
            if (cell.x > range.xMin) opening.Add(cell + Vector2Int.left);
            if (cell.x < range.xMax) opening.Add(cell + Vector2Int.right);
            while (opening.Count > 0)
            {
                var current = opening[0];
                opening.RemoveAt(0);
                closed.Add(current);
                if (IsPassable(current))
                {
                    //MapChunk mapChunk = GetChunkContains(current);
                    //if(chunkCellsDict.TryGetValue(mapChunk, out List<Vector2Int> characterCells))
                    //{
                    //    bool isEmpty = true;
                    //    for(int i = 0; i < characterCells.Count; i++)
                    //    {
                    //        if(current == characterCells[i])
                    //        {
                    //            characterCells.RemoveAt(i);
                    //            isEmpty = false;
                    //            break;
                    //        }
                    //    }
                    //    if(isEmpty)
                    //    {
                    //        emptyCell = current;
                    //        return true;
                    //    }
                    //}
                    //else
                    //{
                    //    characterCells = new List<Vector2Int>(mapChunk.characters.Select(c => (Vector2Int)PathfindingTilemap.WorldToCell(c.transform.position)));
                    //    chunkCellsDict.Add(mapChunk, characterCells);
                    //}
                    if(!HasUnitPlaceholder(GetUnitPlaceholdersContains(current), current))
                    {
                        emptyCell = current;
                        return true;
                    }
                }
                if (current.y < range.yMax && !closed.Contains(current + Vector2Int.up)) opening.Add(current + Vector2Int.up);
                if (current.y > range.yMin && !closed.Contains(current + Vector2Int.down)) opening.Add(current + Vector2Int.down);
                if (current.x > range.xMin && !closed.Contains(current + Vector2Int.left)) opening.Add(current + Vector2Int.left);
                if (current.x < range.xMax && !closed.Contains(current + Vector2Int.right)) opening.Add(current + Vector2Int.right);
            }
            return false;
        }

        public Character GetCharacterAt(Vector2Int cell)
        {
            MapChunk mapChunk = GetChunkContains(cell);
            if (mapChunk != null)
            {
                return GetCharacterAt(mapChunk.characters, cell);
            }
            return null;
        }

        public Character GetCharacterAt(IEnumerable<Character> characters, Vector2Int cell)
        {
            foreach (var character in characters)
            {
                Vector2Int characterCell = (Vector2Int)PathfindingTilemap.WorldToCell(character.transform.position);
                if (characterCell == cell)
                {
                    return character;
                }
            }
            return null;
        }

        public void Rebuild()
        {
            if(rebuildTask != null && rebuildTask.Running)
            {
                rebuildTask.Stop();
            }
            rebuildTask = new Task(BuildMap());
        }

        public ResultPath FindPath(Vector2Int startPoint, Vector2Int endPoint, bool eightWay = false, bool isAbstracth = false)
        {
            if (pathFinder == null)
            {
                throw new Exception("Map not built yet.");
            }
            return eightWay ? pathFinderEightWay.FindPath(startPoint, endPoint, isAbstracth) :
                pathFinder.FindPath(startPoint, endPoint, isAbstracth);
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="startPoint">starting index of the update area</param>
        /// <param name="costs">updated costs</param>
        public void UpdateMap(Vector2Int startPoint, int[][] costs)
        {
            pathFinder.UpdateMap(startPoint, costs);
        }

        public void AddMapObject(MapObject mapObject)
        {
            if (mapObjectList.Contains(mapObject)) return;
            mapObjectList.Add(mapObject);
            if (!mapObjectDict.TryGetValue(mapObject.name, out List<MapObject> list))
            {
                list = new List<MapObject>();
                mapObjectDict.Add(mapObject.name, list);
            }
            list.Add(mapObject);
        }

        public MapObject[] GetMapObjects() => mapObjectList.ToArray();
        public MapObject[] GetMapObjectsOfType(TileType tileType) => mapObjectList.Where(obj => obj.Type == tileType).ToArray();

        public T[] GetMapObjects<T>() where T : MapObject
        {
            return mapObjectList.Where(obj => obj is T).Cast<T>().ToArray();
        }

        public MapObject[] GetMapObjectsByName(string name)
        {
            if (mapObjectDict.TryGetValue(name, out List<MapObject> list))
            {
                return list.ToArray();
            }
            return Array.Empty<MapObject>();
        }

        public void RegisterUnitPlaceholder(Character unit, Vector2Int cell)
        {
            if (unitPlaceholders.ContainsKey(unit))
            {
                UpdateUnitPlaceholder(unit, cell);
                return;
            }
            UnitPlaceholder placeholder = new UnitPlaceholder() { unit = unit, cell = cell };
            unitPlaceholders.Add(unit, placeholder);
            Vector2Int index = new Vector2Int(cell.x - cell.x % mapChunkSize.x, cell.y - cell.y % mapChunkSize.y);
            if (!unitPlaceholdersInChunks.TryGetValue(index, out List<UnitPlaceholder> placeholders))
            {
                placeholders = new List<UnitPlaceholder>();
                unitPlaceholdersInChunks.Add(index, placeholders);
            }
            placeholders.Add(placeholder);
        }

        public void UpdateUnitPlaceholder(Character unit, Vector2Int newCell)
        {
            if (unitPlaceholders.TryGetValue(unit, out UnitPlaceholder placeholder))
            {
                Vector2Int oldIndex = new Vector2Int(placeholder.cell.x - placeholder.cell.x % mapChunkSize.x, placeholder.cell.y - placeholder.cell.y % mapChunkSize.y);
                Vector2Int newIndex = new Vector2Int(newCell.x - newCell.x % mapChunkSize.x, newCell.y - newCell.y % mapChunkSize.y);
                if (oldIndex != newIndex)
                {
                    if (unitPlaceholdersInChunks.TryGetValue(oldIndex, out List<UnitPlaceholder> oldPlaceholders))
                    {
                        oldPlaceholders.Remove(placeholder);
                    }
                    if (!unitPlaceholdersInChunks.TryGetValue(newIndex, out List<UnitPlaceholder> newPlaceholders))
                    {
                        newPlaceholders = new List<UnitPlaceholder>();
                        unitPlaceholdersInChunks.Add(newIndex, newPlaceholders);
                    }
                    newPlaceholders.Add(placeholder);
                }
                placeholder.cell = newCell;
            }
        }

        public void UnregisterUnitPlaceholder(Character unit)
        {
            if (unitPlaceholders.TryGetValue(unit, out UnitPlaceholder placeholder))
            {
                Vector2Int index = new Vector2Int(placeholder.cell.x - placeholder.cell.x % mapChunkSize.x, placeholder.cell.y - placeholder.cell.y % mapChunkSize.y);
                if (unitPlaceholdersInChunks.TryGetValue(index, out List<UnitPlaceholder> placeholders))
                {
                    placeholders.Remove(placeholder);
                }
                unitPlaceholders.Remove(unit);
            }
        }

        public void DrawGizmos()
        {
            pathFinder?.DrawGizmos(pathfindingTilemap);
        }

        IEnumerator BuildMap()
        {
            List<List<int>> costs;
            if (tilemaps.TryGetValue(pathfindingMapName, out Tilemap tilemap))
            {
                var bound = tilemap.cellBounds;
                var size = bound.size;
                costs = new List<List<int>>(size.x);
                int counter = 0;
                for(int x = bound.xMin; x < bound.xMax; x++)
                {
                    List<int> costList = new List<int>(size.y);
                    costs.Add(costList);
                    for(int y = bound.yMin; y < bound.yMax; y++)
                    {
                        int cost = defaultCost;
                        for (int z = bound.zMin; z < bound.zMax; z++)
                        {
                            var tile = tilemap.GetTile(new Vector3Int(x, y, z));
                            if (tile != null)
                            {
                                cost = (tile is ICustomTile customTile) ? Mathf.Clamp(customTile.PassCost, 0, maxCosts) : maxCosts;
                                break;
                            }

                            if(++counter >= maxTraverse)
                            {
                                yield return null;
                                counter = 0;
                            }
                        }
                        costList.Add(cost);
                    }
                }
            }
            else
            {
                throw new Exception("Pathfinding map not found: " + pathfindingMapName);
            }

            yield return null;

            pathFinder = new PathFinder(costs, hierachies, defaultCost, maxCosts, 4);

            yield return null;

            pathFinderEightWay = new PathFinder(costs, hierachies, defaultCost, maxCosts, 4, true);

            CreateMapChunks();

            onBuilt?.Invoke(this);
            rebuildTask = null;
        }
        private void CreateMapChunks()
        {
            if (tilemaps.TryGetValue(pathfindingMapName, out Tilemap tilemap))
            {
                var bounds = tilemap.cellBounds;
                var size = bounds.size;
                if (mapChunkSize.x == 0) mapChunkSize.x = size.x;
                if (mapChunkSize.y == 0) mapChunkSize.y = size.y;
                if (size.x % mapChunkSize.x != 0 || size.y % mapChunkSize.y != 0)
                {
                    throw new Exception("Tilemap size is not a multiple of map chunk size. Should be updated!");
                }
                for (int x = 0; x < size.x / mapChunkSize.x; x++)
                {
                    for (int y = 0; y < size.y / mapChunkSize.y; y++)
                    {
                        Vector2 chunkBottomCorner = tilemap.CellToWorld(new Vector3Int(x * mapChunkSize.x, y * mapChunkSize.y, 0));
                        Vector2 chunkTopCorner = tilemap.CellToWorld(new Vector3Int((x + 1) * mapChunkSize.x, (y + 1) * mapChunkSize.y, 0));
                        Vector2 chunkCenterPos = (chunkBottomCorner + chunkTopCorner) / 2f;
                        MapChunk mapChunk = GameObject.Instantiate(mapChunkPrefab, WorldManager.Instance.transform);
                        Vector2 worldChunkSize = new Vector2(mapChunkSize.x * tilemap.cellSize.x, mapChunkSize.y * tilemap.cellSize.y);
                        mapChunk.SetMapChunkRange(chunkCenterPos, worldChunkSize);
                        mapChunksDict[chunkCenterPos] = mapChunk;
                        mapChunksCellDict.Add(new Vector2Int(mapChunkSize.x * x, mapChunkSize.y * y), mapChunk);
                    }
                }
            }
        }

        private MapChunk GetChunkContains(Vector2Int cell)
        {
            Vector2Int index = new Vector2Int(cell.x - cell.x % mapChunkSize.x, cell.y - cell.y % mapChunkSize.y);
            return mapChunksCellDict.TryGetValue(index, out MapChunk mapChunk) ? mapChunk : null;
        }

        private void UpdateMapChunks(Rect cameraViewRect)
        {
            foreach (var centerPos in mapChunksDict.Keys) 
            {
                MapChunk mapChunk = mapChunksDict[centerPos];
                if (cameraViewRect.Contains(centerPos))
                {
                    if (!activeMapChunks.Contains(mapChunk)) activeMapChunks.Add(mapChunk);
                }
                else
                {
                    if (activeMapChunks.Contains(mapChunk)) activeMapChunks.Remove(mapChunk);
                }
            }
        }

        private List<UnitPlaceholder> GetUnitPlaceholdersContains(Vector2Int cell)
        {
            Vector2Int index = new Vector2Int(cell.x - cell.x % mapChunkSize.x, cell.y - cell.y % mapChunkSize.y);
            return unitPlaceholdersInChunks.TryGetValue(index, out List<UnitPlaceholder> placeholders) ? placeholders : null;
        }

        private bool HasUnitPlaceholder(List<UnitPlaceholder> placeholders, Vector2Int cell)
        {
            if (placeholders == null) return false;
            foreach(var placeholder in placeholders)
            {
                if (placeholder.cell == cell) return true;
            }
            return false;
        }

        public List<Character> GetActiveCharacters()
        {
            List<Character> characters = new List<Character>();
            foreach(var chunk in activeMapChunks)
            {
                characters.AddRange(chunk.characters);
            }
            return characters;
        }
    }

    public class UnitPlaceholder
    {
        public Character unit;
        public Vector2Int cell;
    }
    
}