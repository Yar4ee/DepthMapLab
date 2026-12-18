using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace DepthMapLab
{
    // Главный класс настроек из config.json
    [DataContract]
    public class Lab4Config
    {
        [DataMember(Name = "input")] public Lab4InputCfg Input { get; set; } = new Lab4InputCfg();
        [DataMember(Name = "output")] public Lab4OutputCfg Output { get; set; } = new Lab4OutputCfg();
        [DataMember(Name = "reflection_model")] public Lab4ReflCfg ReflectionModel { get; set; } = new Lab4ReflCfg();
        [DataMember(Name = "light")] public Lab4LightCfg Light { get; set; } = new Lab4LightCfg();
        [DataMember(Name = "camera")] public Lab4CamCfg Camera { get; set; } = new Lab4CamCfg();

        // Чтение JSON-файла
        public static Lab4Config Load(string path)
        {
            using (var fs = File.OpenRead(path))
                return (Lab4Config)new DataContractJsonSerializer(typeof(Lab4Config)).ReadObject(fs);
        }
    }

    // Настройки входного файла
    [DataContract]
    public class Lab4InputCfg
    {
        [DataMember(Name = "file_name")] public string FileName { get; set; } = "DepthMaps1-20/variant8.dat";
        [DataMember(Name = "zero_threshold")] public double ZeroThreshold { get; set; } = 1e-9; // порог фона
        [DataMember(Name = "step")] public int Step { get; set; } = 1;                         // шаг сетки
        [DataMember(Name = "normalize")] public bool Normalize { get; set; } = true;           // вписать в [-1..1]
    }

    // Настройки экспорта
    [DataContract]
    public class Lab4OutputCfg
    {
        [DataMember(Name = "file_name")] public string FileName { get; set; } = "DepthMap_8";
        [DataMember(Name = "formats")] public string[] Formats { get; set; } = { "obj", "ply", "stl" };
    }

    // Настройки модели отражения
    [DataContract]
    public class Lab4ReflCfg
    {
        [DataMember(Name = "name")] public string Name { get; set; } = "phong_blinn";
        [DataMember(Name = "ambient")] public double Ambient { get; set; } = 0.15;
        [DataMember(Name = "diffuse")] public double Diffuse { get; set; } = 0.8;
        [DataMember(Name = "specular")] public double Specular { get; set; } = 0.5;
        [DataMember(Name = "shininess")] public double Shininess { get; set; } = 32;
        [DataMember(Name = "roughness")] public double Roughness { get; set; } = 0.6;
        [DataMember(Name = "albedo")] public double[] Albedo { get; set; } = { 0.85, 0.75, 0.6 };
    }

    // Настройки света
    [DataContract]
    public class Lab4LightCfg
    {
        [DataMember(Name = "direction")] public double[] Direction { get; set; } = { -0.4, 0.6, -0.7 };
        [DataMember(Name = "color")] public double[] Color { get; set; } = { 1, 1, 1 };
        [DataMember(Name = "intensity")] public double Intensity { get; set; } = 1.0;
    }

    // Настройки камеры
    [DataContract]
    public class Lab4CamCfg
    {
        [DataMember(Name = "position")] public double[] Position { get; set; } = { 0, 0, -2.8 };
        [DataMember(Name = "target")] public double[] Target { get; set; } = { 0, 0, 0 };
        [DataMember(Name = "up")] public double[] Up { get; set; } = { 0, 1, 0 };
        [DataMember(Name = "fov_deg")] public double FovDeg { get; set; } = 45;
        [DataMember(Name = "width")] public int Width { get; set; } = 800;
        [DataMember(Name = "height")] public int Height { get; set; } = 600;
    }

    // Свой 3D-вектор (не конфликтует с OpenTK.Vector3)
    public struct Lab4Vec3
    {
        public double X, Y, Z;
        public Lab4Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }

        public static Lab4Vec3 operator +(Lab4Vec3 a, Lab4Vec3 b) => new Lab4Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Lab4Vec3 operator -(Lab4Vec3 a, Lab4Vec3 b) => new Lab4Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Lab4Vec3 operator *(Lab4Vec3 a, double s) => new Lab4Vec3(a.X * s, a.Y * s, a.Z * s);

        // Скалярное произведение
        public static double Dot(Lab4Vec3 a, Lab4Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        // Векторное произведение (для нормалей)
        public static Lab4Vec3 Cross(Lab4Vec3 a, Lab4Vec3 b) => new Lab4Vec3(
            a.Y * b.Z - a.Z * b.Y,
            a.Z * b.X - a.X * b.Z,
            a.X * b.Y - a.Y * b.X);

        public double Len() => Math.Sqrt(Dot(this, this));

        // Нормализация
        public Lab4Vec3 Norm()
        {
            double l = Len();
            return l < 1e-12 ? new Lab4Vec3(0, 0, 1) : this * (1.0 / l);
        }

        // Из массива JSON
        public static Lab4Vec3 From(double[] a, Lab4Vec3 d) =>
            (a != null && a.Length >= 3) ? new Lab4Vec3(a[0], a[1], a[2]) : d;
    }

    // Сетка ЛР4
    public class Lab4Mesh
    {
        public List<Lab4Vec3> Vertices = new List<Lab4Vec3>();
        public List<int[]> Faces = new List<int[]>();
        public int Width, Height;
    }

    // Основная логика ЛР4
    public static class Lab4Processor
    {
        // Чтение бинарного .dat (Height и Width записаны как double)
        public static double[,] ReadDepthMap(string path, out int height, out int width)
        {
            using (var br = new BinaryReader(File.OpenRead(path)))
            {
                height = (int)br.ReadDouble();
                width = (int)br.ReadDouble();

                var d = new double[height, width];

                for (int i = 0; i < height; i++)
                    for (int j = 0; j < width; j++)
                        d[i, j] = br.ReadDouble();

                return d;
            }
        }

        // Построение 3D-сетки по карте глубины
        public static Lab4Mesh BuildMesh(double[,] depth, int height, int width, Lab4InputCfg cfg)
        {
            var mesh = new Lab4Mesh { Width = width, Height = height };
            int step = Math.Max(1, cfg.Step);

            int[,] idx = new int[height, width];
            for (int i = 0; i < height; i++)
                for (int j = 0; j < width; j++)
                    idx[i, j] = -1;

            // 1. Вершины по ненулевым точкам
            for (int i = 0; i < height; i += step)
            {
                for (int j = 0; j < width; j += step)
                {
                    double z = depth[i, j];
                    if (Math.Abs(z) <= cfg.ZeroThreshold) continue; // фон

                    idx[i, j] = mesh.Vertices.Count;

                    // Центрируем и разворачиваем как в ЛР3
                    mesh.Vertices.Add(new Lab4Vec3(
                        j - width / 2.0,
                        -(i - height / 2.0),
                        -z));
                }
            }

            // 2. Треугольники (по 2 на клетку)
            for (int i = 0; i + step < height; i += step)
            {
                for (int j = 0; j + step < width; j += step)
                {
                    int v00 = idx[i, j];
                    int v10 = idx[i, j + step];
                    int v01 = idx[i + step, j];
                    int v11 = idx[i + step, j + step];

                    if (v00 >= 0 && v10 >= 0 && v01 >= 0)
                        mesh.Faces.Add(new[] { v00, v10, v01 });

                    if (v10 >= 0 && v11 >= 0 && v01 >= 0)
                        mesh.Faces.Add(new[] { v10, v11, v01 });
                }
            }

            // 3. Нормализация размера в куб [-1..1]
            if (cfg.Normalize && mesh.Vertices.Count > 0)
            {
                double minX = mesh.Vertices.Min(v => v.X), maxX = mesh.Vertices.Max(v => v.X);
                double minY = mesh.Vertices.Min(v => v.Y), maxY = mesh.Vertices.Max(v => v.Y);
                double minZ = mesh.Vertices.Min(v => v.Z), maxZ = mesh.Vertices.Max(v => v.Z);

                var c = new Lab4Vec3((minX + maxX) / 2, (minY + maxY) / 2, (minZ + maxZ) / 2);
                double size = Math.Max(maxX - minX, Math.Max(maxY - minY, maxZ - minZ));
                double k = size > 1e-12 ? 2.0 / size : 1.0;

                for (int i = 0; i < mesh.Vertices.Count; i++)
                    mesh.Vertices[i] = (mesh.Vertices[i] - c) * k;
            }

            return mesh;
        }

        // Экспорт в OBJ / PLY / STL
        public static void Export(Lab4Mesh mesh, Lab4OutputCfg cfg)
        {
            var inv = CultureInfo.InvariantCulture;
            string F(double v) => v.ToString("0.######", inv);
            string baseName = Path.GetFileNameWithoutExtension(cfg.FileName);

            foreach (string raw in cfg.Formats)
            {
                string fmt = raw.Trim().ToLowerInvariant();
                string path = baseName + "." + fmt;
                var sb = new StringBuilder();

                if (fmt == "obj")
                {
                    foreach (var v in mesh.Vertices)
                        sb.AppendLine($"v {F(v.X)} {F(v.Y)} {F(v.Z)}");

                    foreach (var f in mesh.Faces)
                        sb.AppendLine($"f {f[0] + 1} {f[1] + 1} {f[2] + 1}");
                }
                else if (fmt == "ply")
                {
                    sb.AppendLine("ply\nformat ascii 1.0");
                    sb.AppendLine($"element vertex {mesh.Vertices.Count}");
                    sb.AppendLine("property float x\nproperty float y\nproperty float z");
                    sb.AppendLine($"element face {mesh.Faces.Count}");
                    sb.AppendLine("property list uchar int vertex_indices\nend_header");

                    foreach (var v in mesh.Vertices)
                        sb.AppendLine($"{F(v.X)} {F(v.Y)} {F(v.Z)}");

                    foreach (var f in mesh.Faces)
                        sb.AppendLine($"3 {f[0]} {f[1]} {f[2]}");
                }
                else if (fmt == "stl")
                {
                    sb.AppendLine("solid mesh");

                    foreach (var f in mesh.Faces)
                    {
                        // Теперь тут точно Lab4Vec3
                        Lab4Vec3 a = mesh.Vertices[f[0]];
                        Lab4Vec3 b = mesh.Vertices[f[1]];
                        Lab4Vec3 c = mesh.Vertices[f[2]];

                        Lab4Vec3 n = Lab4Vec3.Cross(b - a, c - a).Norm();

                        sb.AppendLine($"facet normal {F(n.X)} {F(n.Y)} {F(n.Z)}");
                        sb.AppendLine("outer loop");
                        sb.AppendLine($"vertex {F(a.X)} {F(a.Y)} {F(a.Z)}");
                        sb.AppendLine($"vertex {F(b.X)} {F(b.Y)} {F(b.Z)}");
                        sb.AppendLine($"vertex {F(c.X)} {F(c.Y)} {F(c.Z)}");
                        sb.AppendLine("endloop\nendfacet");
                    }

                    sb.AppendLine("endsolid mesh");
                }

                File.WriteAllText(path, sb.ToString(), Encoding.ASCII);
            }
        }
    }
}