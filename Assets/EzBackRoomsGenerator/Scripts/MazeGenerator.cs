using System.Collections.Generic;
using UnityEngine;

public class MazeGenerator : MonoBehaviour
{
    public Vector3Int dimensions;
    public GameObject wallPrefab;
    public List<GameObject> structures = new List<GameObject>();
    public GameObject groundPrefab;
    public GameObject roofPrefab;
    public GameObject lightPrefab;
    public float wallLength = 1.0f;
    [Space]

    private int[,] maze;
    private List<Vector2Int> visitedCells = new List<Vector2Int>();
    private List<GameObject> generatedMesh = new List<GameObject>();
    private GameObject lightsObject;

    public void GenerateMaze()
    {
        ClearMaze();
        if (!IsFloatRound(wallLength))
        {
            Debug.LogWarning("It is not recommended to have the Wall Length to a not round value, please make it round to prevent errors!");
        }

        GameObject mazeObject = new GameObject("Generated Maze");
        mazeObject.transform.parent = transform;

        GameObject wallsObject = new GameObject("Walls");
        wallsObject.transform.parent = mazeObject.transform;

        GameObject groundObject = new GameObject("Ground");
        groundObject.transform.parent = mazeObject.transform;

        GameObject roofObject = new GameObject("Roof");
        roofObject.transform.parent = mazeObject.transform;

        GameObject outerWallsObject = new GameObject("Outer Walls");
        outerWallsObject.transform.parent = mazeObject.transform;

        lightsObject = new GameObject("Lights");
        lightsObject.transform.parent = mazeObject.transform;

        maze = new int[dimensions.x, dimensions.z];
        for (int i = 0; i < dimensions.x; i++)
        {
            for (int j = 0; j < dimensions.z; j++)
            {
                maze[i, j] = 1;
            }
        }

        RecursiveBacktracking(new Vector2Int(0, 0));
        SpawnGround(groundObject);
        SpawnRoof(roofObject);
        SpawnOuterWalls(outerWallsObject);
        SpawnObstacles(wallsObject);
    }

    public void ClearMaze()
    {
        DestroyImmediate(GameObject.Find($"{gameObject.name}/Generated Maze"));
    }

    public void MakeMeshStatic()
    {
        foreach(var mesh in generatedMesh)
        {
            mesh.isStatic = true;
        }
    }

    void RecursiveBacktracking(Vector2Int cell)
    {
        visitedCells.Add(cell);
        List<Vector2Int> neighbors = GetUnvisitedNeighbors(cell);
        while (neighbors.Count > 0)
        {
            int randomIndex = Random.Range(0, neighbors.Count);
            Vector2Int nextCell = neighbors[randomIndex];
            maze[nextCell.x, nextCell.y] = 0;
            maze[(cell.x + nextCell.x) / 2, (cell.y + nextCell.y) / 2] = 0;
            RecursiveBacktracking(nextCell);
            neighbors = GetUnvisitedNeighbors(cell);
        }
    }

    List<Vector2Int> GetUnvisitedNeighbors(Vector2Int cell)
    {
        List<Vector2Int> neighbors = new List<Vector2Int>();
        int step = 2;
        int minX = step;
        int maxX = dimensions.x - step;
        int minY = step;
        int maxY = dimensions.z - step;

        switch (cell.x)
        {
            case int x when x > minX && !visitedCells.Contains(new Vector2Int(x - step, cell.y)):
                neighbors.Add(new Vector2Int(x - step, cell.y));
                break;
            case int x when x < maxX && !visitedCells.Contains(new Vector2Int(x + step, cell.y)):
                neighbors.Add(new Vector2Int(x + step, cell.y));
                break;
        }

        switch (cell.y)
        {
            case int y when y > minY && !visitedCells.Contains(new Vector2Int(cell.x, y - step)):
                neighbors.Add(new Vector2Int(cell.x, y - step));
                break;
            case int y when y < maxY && !visitedCells.Contains(new Vector2Int(cell.x, y + step)):
                neighbors.Add(new Vector2Int(cell.x, y + step));
                break;
        }

        return neighbors;
    }

    void SpawnObstacles(GameObject wallParent)
    {
        for (int i = 0; i < dimensions.x; i++)
        {
            for (int j = 0; j < dimensions.z; j++)
            {
                if (maze[i, j] == 1)
                {
                    if(Random.Range(0, 2) < 1)
                    {
                        Vector3 position = new Vector3(i * 2, 0, j * 2);
                        int randomStructure = Random.Range(0, structures.Count);
                        GameObject structure = Instantiate(structures[randomStructure], position, Quaternion.identity, wallParent.transform);
                        structure.transform.Rotate(Vector3.up, Random.Range(0, 4) * 90);
                        structure.transform.localScale = new Vector3(structures[randomStructure].transform.localScale.x, dimensions.y, structures[randomStructure].transform.localScale.z);
                        structure.name = "Structure";
                        generatedMesh.Add(structure);
                    }
                    else
                    {
                        Vector3 position = new Vector3(i * wallLength, 0, j * wallLength);
                        GameObject wall = Instantiate(wallPrefab, position, Quaternion.identity, wallParent.transform);
                        wall.transform.localScale = new Vector3(wallPrefab.transform.localScale.x, dimensions.y, wallPrefab.transform.localScale.z);
                        wall.name = wallPrefab.name;
                        wall.transform.Rotate(Vector3.up, Random.Range(0, 4) * 90);
                        generatedMesh.Add(wall);

                        Vector3 wallDirection = Vector3.zero;
                        if (i > 0 && maze[i - 1, j] == 0)
                        {
                            wallDirection = Vector3.left;
                        }
                        else if (i < dimensions.x - 1 && maze[i + 1, j] == 0)
                        {
                            wallDirection = Vector3.right;
                        }
                        else if (j > 0 && maze[i, j - 1] == 0)
                        {
                            wallDirection = Vector3.back;
                        }
                        else if (j < dimensions.z - 1 && maze[i, j + 1] == 0)
                        {
                            wallDirection = Vector3.forward;
                        }

                        Vector3 lightPosition = new Vector3((i + 0.5f) * wallLength, dimensions.y * 0.5f, (j + 0.5f) * wallLength);
                        if (wallDirection != Vector3.zero)
                        {
                            lightPosition += wallDirection * (wallLength / 4f);
                        }
                        Instantiate(lightPrefab, lightPosition, lightPrefab.transform.rotation, lightsObject.transform);
                    }
                }
            }
        }
    }


    void SpawnGround(GameObject parent)
    {
        float groundWidth = dimensions.x * wallLength;
        float groundHeight = dimensions.z * wallLength;
        Vector3 groundPosition = new Vector3(groundWidth / 2f - wallLength / 2f, -dimensions.y / 2f, groundHeight / 2f - wallLength / 2f);

        GameObject ground = Instantiate(groundPrefab, groundPosition, Quaternion.identity, parent.transform);
        ground.name = groundPrefab.name;
        ground.transform.localScale = new Vector3(groundWidth * 0.1f, 0.1f, groundHeight * 0.1f);
        generatedMesh.Add(ground);
    }

    void SpawnRoof(GameObject parent)
    {
        float roofWidth = dimensions.x * wallLength;
        float roofDepth = dimensions.z * wallLength;
        Vector3 roofPosition = new Vector3(roofWidth / 2f - wallLength / 2f, dimensions.y / 2f, roofDepth / 2f - wallLength / 2f);

        GameObject roof = Instantiate(roofPrefab, roofPosition, Quaternion.identity, parent.transform);
        roof.name = roofPrefab.name;
        roof.transform.Rotate(Vector3.forward, 180);
        roof.transform.localScale = new Vector3(roofWidth * 0.1f, 0.1f, roofDepth * 0.1f);
        generatedMesh.Add(roof);
    }

    void SpawnOuterWalls(GameObject parent)
    {

        for (int i = 0; i <= dimensions.x; i++)
        {
            Vector3 posPositiveWidth = new Vector3(i * wallLength, 0f, 0f) + Vector3.left + Vector3.back;
            GameObject outerWall1 = Instantiate(wallPrefab, posPositiveWidth, Quaternion.identity, parent.transform);
            outerWall1.transform.localScale = new Vector3(wallPrefab.transform.localScale.x, dimensions.y, wallPrefab.transform.localScale.z);
            outerWall1.transform.Rotate(Vector3.up, 90);
            generatedMesh.Add(outerWall1);

            Vector3 posNegativeWidth = new Vector3(i * wallLength, 0f, dimensions.z * wallLength) + Vector3.left + Vector3.back;
            GameObject outerWall2 = Instantiate(wallPrefab, posNegativeWidth, Quaternion.identity, parent.transform);
            outerWall2.transform.localScale = new Vector3(wallPrefab.transform.localScale.x, dimensions.y, wallPrefab.transform.localScale.z);
            outerWall2.transform.Rotate(Vector3.up, 90);
            generatedMesh.Add(outerWall2);
        }

        for (int i = 0; i <= dimensions.z; i++)
        {
            Vector3 posPositiveHeight = new Vector3(0f, 0f, i * wallLength) + Vector3.left + Vector3.back;
            GameObject outerWall3 = Instantiate(wallPrefab, posPositiveHeight, Quaternion.identity, parent.transform);
            outerWall3.transform.localScale = new Vector3(wallPrefab.transform.localScale.x, dimensions.y, wallPrefab.transform.localScale.z);
            generatedMesh.Add(outerWall3);

            Vector3 posNegativeHeight = new Vector3(dimensions.x * wallLength, 0f, i * wallLength) + Vector3.left + Vector3.back;
            GameObject outerWall4 = Instantiate(wallPrefab, posNegativeHeight, Quaternion.identity, parent.transform);
            outerWall4.transform.localScale = new Vector3(wallPrefab.transform.localScale.x, dimensions.y, wallPrefab.transform.localScale.z);
            generatedMesh.Add(outerWall3);
        }
    }

    public bool IsFloatRound(float value, float epsilon = 0.0001f)
    {
        return Mathf.Abs(value - Mathf.Round(value)) < epsilon;
    }

}