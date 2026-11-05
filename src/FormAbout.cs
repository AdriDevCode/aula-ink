using System;
using System.Windows.Forms;

namespace gInk
{
    public partial class FormAbout : Form
    {
        public FormAbout()
        {
            InitializeComponent();
        }

        private void FormAbout_Load(object sender, EventArgs e)
        {
            Text = "Acerca de Aula Ink";
            Icon = Root.LoadAulaIcon(SystemInformation.SmallIconSize);
            var version = new Version(Application.ProductVersion).ToString(3);
            textBox1.Lines = new[]
            {
                "Aula Ink " + version,
                "© 2026 AdriDev · Cambios de Aula Ink",
                "ppInk · © 2020–2024 Pubpub-ZZ",
                "gInk · © 2016–2020 Weizhi Nai",
                "Licencia MIT · github.com/pubpub-zz/ppInk",
                "Algunos iconos originales son de Freepik.com."
            };
        }
    }
}
