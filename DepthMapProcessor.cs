using System;
using System.Collections.Generic;
using System.IO;
using OpenTK; // Vector3 для хранения координат

namespace DepthMapLab
{
    public class MeshData
    {
        public List<Vector3> Vertices { get; set; } = new List<Vector3>();
        public List<int[]> Faces { get; set; } = new List<int[]>();
    }

    public static class DepthMapProcessor
    {
        public static double[,] ReadDepthMap(string filePath, out int height, out int width)
        {
            using (var reader = new BinaryReader(File.OpenRead(filePath)))
            {
                // Читаем как double и приводим к int!
                height = (int)reader.ReadDouble();
                width = (int)reader.ReadDouble();

                System.Diagnostics.Debug.WriteLine($"Прочитано: Height={height}, Width={width}");

                double[,] depthMap = new double[height, width];
                for (int i = 0; i < height; i++)
                {
                    for (int j = 0; j < width; j++)
                    {
                        depthMap[i, j] = reader.ReadDouble();

                        if (i == 0 && j < 3)
                            System.Diagnostics.Debug.WriteLine($"Глубина [{i},{j}] = {depthMap[i, j]}");
                    }
                }
                return depthMap;
            }
        }

        //Построение 3D-сетки
        public static MeshData BuildMesh(double[,] depthMap, int height, int width)
        {
            MeshData mesh = new MeshData();
            int[,] indexMap = new int[height, width];

            // Масштаб по Z, чтобы модель не была сплющенной
            float zScale = 1.0f;

            for (int i = 0; i < height; i++)
            {
                for (int j = 0; j < width; j++)
                {
                    indexMap[i, j] = -1;
                    if (depthMap[i, j] > 0)
                    {
                        indexMap[i, j] = mesh.Vertices.Count;

                        // Центрируем модель по X и Y, а по Y еще инвертируем
                        float x = j - (width / 2.0f);
                        float y = -(i - (height / 2.0f));
                        float z = -(float)depthMap[i, j] * zScale;

                        mesh.Vertices.Add(new Vector3(x, y, z));
                    }
                }
            }

            //треугольники из соседних пикселей
            for (int i = 0; i < height - 1; i++)
            {
                for (int j = 0; j < width - 1; j++)
                {
                    int v00 = indexMap[i, j];
                    int v10 = indexMap[i, j + 1];
                    int v01 = indexMap[i + 1, j];
                    int v11 = indexMap[i + 1, j + 1];

                    //Если все 4 вершины существуют, создаем 2 треугольника
                    if (v00 != -1 && v10 != -1 && v01 != -1 && v11 != -1)
                    {
                        mesh.Faces.Add(new[] { v00, v10, v01 });
                        mesh.Faces.Add(new[] { v10, v11, v01 });
                    }
                }
            }
            return mesh;
        }

        //Экспорт в формат .PLY (ASCII)
        public static void ExportToPly(MeshData mesh, string filePath)
        {
            using (var writer = new StreamWriter(filePath))
            {
                // Заголовок файла PLY
                writer.WriteLine("ply");
                writer.WriteLine("format ascii 1.0");
                writer.WriteLine($"element vertex {mesh.Vertices.Count}");
                writer.WriteLine("property float x");
                writer.WriteLine("property float y");
                writer.WriteLine("property float z");
                writer.WriteLine($"element face {mesh.Faces.Count}");
                writer.WriteLine("property list uchar int vertex_indices");
                writer.WriteLine("end_header");

                //Записываем вершины
                foreach (var v in mesh.Vertices)
                {
                    writer.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "{0} {1} {2}", v.X, v.Y, v.Z));
                }

                //Записываем грани
                foreach (var f in mesh.Faces)
                {
                    writer.WriteLine($"3 {f[0]} {f[1]} {f[2]}");
                }
            }
        }
    }
}