using Microsoft.AspNetCore.Mvc;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas.Parser;

public class ResumeController : Controller
{
    private readonly IWebHostEnvironment _env;
    private readonly DatabaseHelper _db;

    public ResumeController(IWebHostEnvironment env, DatabaseHelper db)
    {
        _env = env;
        _db = db;
    }

    public IActionResult Upload()
    {
        return View();
    }

    public IActionResult Ranking()
    {
        var resumes = new List<dynamic>();

        using (var conn = _db.GetConnection())
        {
            conn.Open();

            string query = "SELECT * FROM resumes ORDER BY score DESC";

            using (var cmd = new MySql.Data.MySqlClient.MySqlCommand(query, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    resumes.Add(new
                    {
                        Name = reader["name"].ToString(),
                        Score = reader["score"].ToString(),
                        File = reader["filename"].ToString()
                    });
                }
            }
        }

        return View(resumes);
    }

    [HttpPost]
    public async Task<IActionResult> Upload(IFormFile resumeFile)
    {
        if (resumeFile != null && resumeFile.Length > 0)
        {
            string uploadPath = Path.Combine(_env.WebRootPath, "uploads");

            if (!Directory.Exists(uploadPath))
                Directory.CreateDirectory(uploadPath);

            string filePath = Path.Combine(uploadPath, resumeFile.FileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await resumeFile.CopyToAsync(stream);
            }

            //EXTRACT TEXT FROM PDF
            string extractedText = "";

            using (PdfReader reader = new PdfReader(filePath))
            using (PdfDocument pdf = new PdfDocument(reader))
            {
                for (int i = 1; i <= pdf.GetNumberOfPages(); i++)
                {
                    extractedText += PdfTextExtractor.GetTextFromPage(pdf.GetPage(i));
                }
            }
            int score = CalculateScore(extractedText);
            var breakdown = GetScoreBreakdown(extractedText);

            using (var conn = _db.GetConnection())
            {
                conn.Open();

                string query = @"INSERT INTO resumes (name, email, skills, score, filename) 
                     VALUES (@name, @email, @skills, @score, @filename)";

                using (var cmd = new MySql.Data.MySqlClient.MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@name", "Unknown");
                    cmd.Parameters.AddWithValue("@email", "Unknown");
                    cmd.Parameters.AddWithValue("@skills", extractedText);
                    cmd.Parameters.AddWithValue("@score", score);
                    cmd.Parameters.AddWithValue("@filename", resumeFile.FileName);

                    cmd.ExecuteNonQuery();
                }
            }

            // TEMP: show part of extracted text
            ViewBag.Message = "File uploaded & analyzed!";
            ViewBag.ExtractedText = extractedText.Substring(0, Math.Min(500, extractedText.Length));
            ViewBag.Score = score;
            ViewBag.Breakdown = breakdown;
        }
        else
        {
            ViewBag.Message = "Please upload a valid PDF file.";
        }

        return View();
    }

    private int CalculateScore(string text)
    {
        int score = 0;
        text = text.ToLower();

        // 🔹 SKILLS (Technical)
        string[] skills = { "python", "java", "c++", "sql", "html", "css", "javascript", "react", "node", "asp.net", "machine learning", "ai", "data structures" };
        foreach (var skill in skills)
        {
            if (text.Contains(skill)) score += 5;
        }

        // 🔹 PROJECTS
        if (text.Contains("project")) score += 15;
        if (text.Contains("developed") || text.Contains("built")) score += 10;

        // 🔹 INTERNSHIPS / EXPERIENCE
        if (text.Contains("intern")) score += 15;
        if (text.Contains("experience")) score += 10;

        // 🔹 CERTIFICATIONS
        if (text.Contains("certification") || text.Contains("certified")) score += 15;

        // 🔹 LANGUAGES (Human)
        string[] languages = { "english", "hindi", "marathi" };
        foreach (var lang in languages)
        {
            if (text.Contains(lang)) score += 2;
        }

        // 🔹 EDUCATION BONUS
        if (text.Contains("bachelor") || text.Contains("b.tech") || text.Contains("degree"))
            score += 10;

        return score;
    }
    private Dictionary<string, int> GetScoreBreakdown(string text)
    {
        text = text.ToLower();
        var breakdown = new Dictionary<string, int>();

        breakdown["Skills"] = text.Contains("python") || text.Contains("java") ? 10 : 0;
        breakdown["Projects"] = text.Contains("project") ? 15 : 0;
        breakdown["Internships"] = text.Contains("intern") ? 15 : 0;
        breakdown["Certifications"] = text.Contains("certification") ? 15 : 0;
        breakdown["Education"] = text.Contains("b.tech") ? 10 : 0;

        return breakdown;
    }
}