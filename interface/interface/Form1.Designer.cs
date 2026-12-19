namespace internal interface;

partial class Form1
{
    /// <summary>
    ///  Required designer variable.
    /// </summary>
    private System.ComponentModel.IContainer components = null;

    /// <summary>
    ///  Clean up any resources being used.
    /// </summary>
    /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    /// <summary>
    ///  Required method for Designer support - do not modify
    ///  the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent()
    {
        browse = new Button();
        button2 = new Button();
        txtdirectory = new TextBox();
        openFileDialog1 = new OpenFileDialog();
        SuspendLayout();
        // 
        // browse
        // 
        browse.BackColor = SystemColors.ActiveBorder;
        browse.FlatStyle = FlatStyle.Flat;
        browse.Font = new Font("Segoe UI", 10F);
        browse.Location = new Point(587, 96);
        browse.Name = "browse";
        browse.Padding = new Padding(0, 0, 0, 6);
        browse.Size = new Size(40, 33);
        browse.TabIndex = 0;
        browse.Text = "...";
        browse.UseVisualStyleBackColor = false;
        browse.Click += browse_Click;
        // 
        // button2
        // 
        button2.AutoSize = true;
        button2.BackColor = SystemColors.ActiveCaption;
        button2.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        button2.Location = new Point(373, 186);
        button2.Name = "button2";
        button2.Size = new Size(235, 70);
        button2.TabIndex = 1;
        button2.Text = "Upload Selected File";
        button2.UseVisualStyleBackColor = false;
        button2.Click += button2_Click_1;
        // 
        // txtdirectory
        // 
        txtdirectory.Location = new Point(317, 85);
        txtdirectory.Multiline = true;
        txtdirectory.Name = "txtdirectory";
        txtdirectory.Size = new Size(249, 55);
        txtdirectory.TabIndex = 2;
        txtdirectory.TextChanged += txtdirectory_TextChanged;
        // 
        // openFileDialog1
        // 
        openFileDialog1.FileName = "openFileDialog1";
        // 
        // Form1
        // 
        AutoScaleDimensions = new SizeF(8F, 20F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1280, 717);
        Controls.Add(txtdirectory);
        Controls.Add(button2);
        Controls.Add(browse);
        Name = "Form1";
        Padding = new Padding(0, 0, 0, 5);
        Text = "Form1";
        Load += Form1_Load;
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private Button browse;
    private Button button2;
    private TextBox txtdirectory;
    private OpenFileDialog openFileDialog1;
}
