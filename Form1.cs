using System;
using System.Windows.Forms;
using OpenTK;
using OpenTK.Graphics.OpenGL;

namespace DepthMapLab
{
    public partial class Form1 : Form
    {
        private MeshData currentMesh = null;

        // Переменные для вращения мышью
        private float rotationX = 0.0f;
        private float rotationY = 0.0f;
        private bool isDragging = false;
        private int lastMouseX, lastMouseY;

        public Form1()
        {
            InitializeComponent();

            // Привязываем события к GLControl
            this.glControl1.Paint += new PaintEventHandler(this.glControl1_Paint);
            this.glControl1.Resize += new EventHandler(this.glControl1_Resize);
            this.glControl1.MouseDown += new MouseEventHandler(this.glControl1_MouseDown);
            this.glControl1.MouseMove += new MouseEventHandler(this.glControl1_MouseMove);
            this.glControl1.MouseUp += new MouseEventHandler(this.glControl1_MouseUp);

            this.btnLoad.Click += new EventHandler(this.btnLoad_Click);
        }

        // Нажатие на кнопку загрузки
        private void btnLoad_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = "Файлы данных (*.dat)|*.dat|Все файлы (*.*)|*.*";
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        var depthMap = DepthMapProcessor.ReadDepthMap(ofd.FileName, out int height, out int width);
                        currentMesh = DepthMapProcessor.BuildMesh(depthMap, height, width);

                        string plyPath = System.IO.Path.ChangeExtension(ofd.FileName, ".ply");
                        DepthMapProcessor.ExportToPly(currentMesh, plyPath);

                        MessageBox.Show($"Модель построена! Вершин: {currentMesh.Vertices.Count}", "Успех");
                        glControl1.Invalidate();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Ошибка: " + ex.Message);
                    }
                }
            }
        }

        // Настройка OpenGL при изменении размера окна
        private void glControl1_Resize(object sender, EventArgs e)
        {
            if (glControl1.ClientSize.Height == 0) return;
            GL.Viewport(0, 0, glControl1.ClientSize.Width, glControl1.ClientSize.Height);
            glControl1.Invalidate();
        }

        // отрисовка 3D
        private void glControl1_Paint(object sender, PaintEventArgs e)
        {
            GL.ClearColor(0.2f, 0.2f, 0.2f, 1.0f); // Серый фон
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
            GL.Enable(EnableCap.DepthTest);

            if (currentMesh == null)
            {
                glControl1.SwapBuffers();
                return;
            }

            // Настройка проекции
            GL.MatrixMode(MatrixMode.Projection);
            GL.LoadIdentity();
            Matrix4 perspective = Matrix4.CreatePerspectiveFieldOfView(MathHelper.PiOver4,
                (float)glControl1.ClientSize.Width / glControl1.ClientSize.Height, 1.0f, 5000f);
            GL.LoadMatrix(ref perspective);

            // Настройка камеры
            GL.MatrixMode(MatrixMode.Modelview);
            GL.LoadIdentity();
            GL.Translate(0.0f, 0.0f, -900.0f); // Отодвигаем камеру на 900, чтобы модель влезла

            // Вращение мышкой
            GL.Rotate(rotationX, 1.0f, 0.0f, 0.0f);
            GL.Rotate(rotationY, 0.0f, 1.0f, 0.0f);

            // Рисуем модель
            GL.Begin(PrimitiveType.Triangles);
            GL.Color3(1.0f, 0.6f, 0.2f); // Оранжевый цвет

            foreach (var face in currentMesh.Faces)
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector3 v = currentMesh.Vertices[face[i]];
                    GL.Vertex3(v.X, v.Y, v.Z);
                }
            }

            GL.End();
            glControl1.SwapBuffers();
        }

        // Управление мышью (Вращение)
        private void glControl1_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                isDragging = true;
                lastMouseX = e.X;
                lastMouseY = e.Y;
            }
        }

        private void glControl1_MouseMove(object sender, MouseEventArgs e)
        {
            if (isDragging)
            {
                rotationY += (e.X - lastMouseX) * 0.5f;
                rotationX += (e.Y - lastMouseY) * 0.5f;
                lastMouseX = e.X;
                lastMouseY = e.Y;
                glControl1.Invalidate(); 
            }
        }

        private void changeBtn_Click(object sender, EventArgs e)
        {
            Form2 newForm = new Form2();

            newForm.FormClosed += (s, args) =>
            {
                if (newForm.ReturningToMain)
                    this.Show();   
                else
                    this.Close();
            };

            this.Hide();
            newForm.Show();

        }

        private void glControl1_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                isDragging = false;
            }
        }
    }
}