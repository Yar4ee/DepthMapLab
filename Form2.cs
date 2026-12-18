using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace DepthMapLab
{
    public partial class Form2 : Form
    {
        private Lab4Config lab4Cfg;   // настройки из config.json
        private Lab4Mesh lab4Mesh;    // построенная 3D-сетка
        private bool isInitializing = true; // защита от лишней отрисовки при старте
        public bool ReturningToMain { get; private set; }

        public Form2()
        {
            InitializeComponent(); // создаёт элементы из дизайнера

            // Поправим текст кнопки экспорта, чтобы не было второй "Отрисовать"
            btnExport.Text = "Экспорт OBJ/PLY/STL";

            // Автоматическая перерисовка при смене модели в ComboBox
            cmbModel.SelectedIndexChanged += (s, e) =>
            {
                if (isInitializing) return;
                if (lab4Cfg == null || lab4Mesh == null) return;
                if (cmbModel.SelectedItem == null) return;

                lab4Cfg.ReflectionModel.Name = cmbModel.SelectedItem.ToString();
                Render();
            };

            // Экспорт в OBJ / PLY / STL
            btnExport.Click += (s, e) =>
            {
                if (lab4Cfg == null || lab4Mesh == null) return;

                Lab4Processor.Export(lab4Mesh, lab4Cfg.Output);
                MessageBox.Show(
                    "Экспортировано: " + string.Join(", ", lab4Cfg.Output.Formats),
                    "Экспорт");
            };

            // Сохранение текущей картинки в BMP
            btnSaveBmp.Click += (s, e) => SaveBmp();

            // Загрузка конфига, карты глубины и первая отрисовка
            try
            {
                lab4Cfg = Lab4Config.Load("config.json");

                var depth = Lab4Processor.ReadDepthMap(
                    lab4Cfg.Input.FileName, out int h, out int w);

                lab4Mesh = Lab4Processor.BuildMesh(depth, h, w, lab4Cfg.Input);

                // Выставляем модель из конфига без лишнего рендера
                string modelName = (lab4Cfg.ReflectionModel.Name ?? "lambert").ToLower();
                int idx = cmbModel.Items.IndexOf(modelName);
                cmbModel.SelectedIndex = idx >= 0 ? idx : 0;

                isInitializing = false;

                // Первая отрисовка
                Render();
            }
            catch (Exception ex)
            {
                isInitializing = false;
                MessageBox.Show(ex.ToString(), "Ошибка ЛР4");
            }
        }

        // Сохранение картинки в файл .bmp
        private void SaveBmp()
        {
            if (picCanvas.Image == null || lab4Cfg == null) return;

            using (var sfd = new SaveFileDialog())
            {
                sfd.Filter = "BMP (*.bmp)|*.bmp";
                sfd.FileName = "render_" + (lab4Cfg.ReflectionModel.Name ?? "model") + ".bmp";

                if (sfd.ShowDialog() == DialogResult.OK)
                {
                    picCanvas.Image.Save(sfd.FileName, System.Drawing.Imaging.ImageFormat.Bmp);
                    lblInfo.Text = "Сохранено: " + sfd.FileName;
                }
            }
        }

        // Отрисовка модели на PictureBox (Canvas)
        private void Render()
        {
            if (lab4Cfg == null || lab4Mesh == null) return;

            int W = lab4Cfg.Camera.Width;
            int H = lab4Cfg.Camera.Height;
            var bmp = new Bitmap(W, H);
            var g = Graphics.FromImage(bmp);

            // Камера
            Lab4Vec3 camPos = Lab4Vec3.From(lab4Cfg.Camera.Position, new Lab4Vec3(0, 0, -2.8));
            Lab4Vec3 target = Lab4Vec3.From(lab4Cfg.Camera.Target, new Lab4Vec3(0, 0, 0));
            Lab4Vec3 up = Lab4Vec3.From(lab4Cfg.Camera.Up, new Lab4Vec3(0, 1, 0));

            Lab4Vec3 fw = (target - camPos).Norm();
            Lab4Vec3 rt = Lab4Vec3.Cross(fw, up).Norm();
            Lab4Vec3 camUp = Lab4Vec3.Cross(rt, fw).Norm();

            double focal = (H * 0.5) / Math.Tan(lab4Cfg.Camera.FovDeg * Math.PI / 360.0);

            // Перевод 3D -> 2D
            PointF Project(Lab4Vec3 p)
            {
                Lab4Vec3 r = p - camPos;
                double vx = Lab4Vec3.Dot(r, rt);
                double vy = Lab4Vec3.Dot(r, camUp);
                double vz = Math.Max(0.05, Lab4Vec3.Dot(r, fw));

                return new PointF(
                    (float)(W / 2 + vx * focal / vz),
                    (float)(H / 2 - vy * focal / vz));
            }

            // Расчёт цвета по выбранной модели отражения
            Color Shade(Lab4Vec3 n, Lab4Vec3 v)
            {
                var r = lab4Cfg.ReflectionModel;
                var alb = Lab4Vec3.From(r.Albedo, new Lab4Vec3(0.8, 0.8, 0.8));
                var lc = Lab4Vec3.From(lab4Cfg.Light.Color, new Lab4Vec3(1, 1, 1));
                Lab4Vec3 L = Lab4Vec3.From(lab4Cfg.Light.Direction, new Lab4Vec3(0, 0, -1)).Norm();

                double ndl = Math.Max(0, Lab4Vec3.Dot(n, L));
                double I = r.Ambient;
                string m = r.Name.ToLower();

                if (m.Contains("lambert"))
                {
                    // Модель Ламберта
                    I += r.Diffuse * ndl;
                }
                else if (m.Contains("blinn"))
                {
                    // Модель Фонга-Блинна
                    Lab4Vec3 Hv = (L + v).Norm();
                    I += r.Diffuse * ndl
                         + r.Specular * Math.Pow(Math.Max(0, Lab4Vec3.Dot(n, Hv)), r.Shininess);
                }
                else if (m.Contains("oren"))
                {
                    // Модель Орена-Найара
                    double ndv = Math.Max(0, Lab4Vec3.Dot(n, v));

                    if (ndl > 0 && ndv > 0)
                    {
                        double s2 = r.Roughness * r.Roughness;
                        double A = 1 - 0.5 * s2 / (s2 + 0.33);
                        double B = 0.45 * s2 / (s2 + 0.09);

                        double ti = Math.Acos(Math.Max(-1, Math.Min(1, ndl)));
                        double tr = Math.Acos(Math.Max(-1, Math.Min(1, ndv)));

                        double al = Math.Max(ti, tr);
                        double be = Math.Min(ti, tr);

                        Lab4Vec3 lp = L - n * ndl;
                        Lab4Vec3 vp = v - n * ndv;

                        double cp = (lp.Len() > 1e-9 && vp.Len() > 1e-9)
                            ? Math.Max(0, Lab4Vec3.Dot(lp.Norm(), vp.Norm()))
                            : 1.0;

                        double term = A + B * cp * Math.Sin(al) * Math.Tan(Math.Min(be, 1.56));
                        I += r.Diffuse * ndl * Math.Max(0, term);
                    }
                }
                else
                {
                    I += r.Diffuse * ndl;
                }

                I *= lab4Cfg.Light.Intensity;

                return Color.FromArgb(
                    (int)(255 * Math.Min(1, alb.X * lc.X * I)),
                    (int)(255 * Math.Min(1, alb.Y * lc.Y * I)),
                    (int)(255 * Math.Min(1, alb.Z * lc.Z * I)));
            }

            g.Clear(Color.Black);
            g.SmoothingMode = SmoothingMode.None;

            var brush = new SolidBrush(Color.White);

            // Painter's algorithm: дальние треугольники рисуем первыми
            foreach (var face in lab4Mesh.Faces.OrderByDescending(tri =>
                Lab4Vec3.Dot(
                    (lab4Mesh.Vertices[tri[0]] + lab4Mesh.Vertices[tri[1]] + lab4Mesh.Vertices[tri[2]]) * (1.0 / 3)
                    - camPos, fw)))
            {
                Lab4Vec3 a = lab4Mesh.Vertices[face[0]];
                Lab4Vec3 b = lab4Mesh.Vertices[face[1]];
                Lab4Vec3 c = lab4Mesh.Vertices[face[2]];

                Lab4Vec3 n = Lab4Vec3.Cross(b - a, c - a).Norm();
                Lab4Vec3 center = (a + b + c) * (1.0 / 3);
                Lab4Vec3 view = (camPos - center).Norm();

                // Нормаль должна смотреть в сторону камеры
                if (Lab4Vec3.Dot(n, view) < 0)
                    n = n * -1;

                brush.Color = Shade(n, view);
                g.FillPolygon(brush, new[] { Project(a), Project(b), Project(c) });
            }

            brush.Dispose();
            g.Dispose();

            if (picCanvas.Image != null)
                picCanvas.Image.Dispose();

            picCanvas.Image = bmp;

            lblInfo.Text =
                $"Вершин: {lab4Mesh.Vertices.Count}, граней: {lab4Mesh.Faces.Count}, модель: {lab4Cfg.ReflectionModel.Name}";
        }

        private void backBtn_Click(object sender, EventArgs e)
        {
            ReturningToMain = true;
            this.Close();
        }
    }
}