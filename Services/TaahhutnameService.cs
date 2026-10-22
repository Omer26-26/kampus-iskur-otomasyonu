using System;
using System.IO;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using IskurOtomasyonu.Models;

namespace IskurOtomasyonu.Services
{
    public interface ITaahhutnameService
    {
        byte[] GenerateTaahhutnameWord(string? tcNo = null, string? fullName = null, string? studentNo = null, string? faculty = null, string? department = null, string? iban = null, string? phone = null, string? appType = null);
    }

    public class TaahhutnameService : ITaahhutnameService
    {
        public byte[] GenerateTaahhutnameWord(string? tcNo = null, string? fullName = null, string? studentNo = null, string? faculty = null, string? department = null, string? iban = null, string? phone = null, string? appType = null)
        {
            using (var memoryStream = new MemoryStream())
            {
                using (var wordDoc = WordprocessingDocument.Create(memoryStream, WordprocessingDocumentType.Document, true))
                {
                    var mainPart = wordDoc.AddMainDocumentPart();
                    mainPart.Document = new Document();
                    var body = mainPart.Document.AppendChild(new Body());

                    // Document Styling & Margins
                    var sectionProps = new SectionProperties();
                    var pageMargin = new PageMargin()
                    {
                        Top = 1134, // ~2 cm in dxa
                        Bottom = 1134,
                        Left = 1134,
                        Right = 1134
                    };
                    sectionProps.Append(pageMargin);

                    // 1. BAŞLIK BÖLÜMÜ
                    body.Append(CreateParagraph("T.C.", 24, true, JustificationValues.Center, "003366"));
                    body.Append(CreateParagraph("ÇALIŞMA VE SOSYAL GÜVENLİK BAKANLIĞI", 24, true, JustificationValues.Center, "003366"));
                    body.Append(CreateParagraph("TÜRKİYE İŞ KURUMU GENEL MÜDÜRLÜĞÜ", 22, true, JustificationValues.Center, "003366"));
                    body.Append(CreateParagraph("İŞKUR GENÇLİK PROGRAMI KATILIMCI TAAHHÜTNAMESİ", 26, true, JustificationValues.Center, "D32F2F", true));

                    body.Append(CreateParagraph("", 12)); // Boşluk

                    // 2. KATILIMCI BİLGİLERİ TABLOSU
                    var table = new Table();

                    var tblPr = new TableProperties(
                        new TableBorders(
                            new TopBorder { Val = BorderValues.Single, Size = 6, Color = "003366" },
                            new BottomBorder { Val = BorderValues.Single, Size = 6, Color = "003366" },
                            new LeftBorder { Val = BorderValues.Single, Size = 6, Color = "003366" },
                            new RightBorder { Val = BorderValues.Single, Size = 6, Color = "003366" },
                            new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4, Color = "CCCCCC" },
                            new InsideVerticalBorder { Val = BorderValues.Single, Size = 4, Color = "CCCCCC" }
                        ),
                        new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
                        new TableJustification { Val = TableRowAlignmentValues.Center }
                    );
                    table.AppendChild(tblPr);

                    AddTableRow(table, "T.C. Kimlik Numarası", string.IsNullOrWhiteSpace(tcNo) ? "........................................................" : tcNo);
                    AddTableRow(table, "Adı ve Soyadı", string.IsNullOrWhiteSpace(fullName) ? "........................................................" : fullName);
                    AddTableRow(table, "Öğrenci Numarası", string.IsNullOrWhiteSpace(studentNo) ? "........................................................" : studentNo);
                    AddTableRow(table, "Fakülte / Yüksekokul", string.IsNullOrWhiteSpace(faculty) ? "........................................................" : faculty);
                    AddTableRow(table, "Bölüm / Program", string.IsNullOrWhiteSpace(department) ? "........................................................" : department);
                    AddTableRow(table, "İletişim (Telefon / GSM)", string.IsNullOrWhiteSpace(phone) ? "........................................................" : phone);
                    AddTableRow(table, "Banka IBAN Numarası", string.IsNullOrWhiteSpace(iban) ? "TR...................................................." : iban);
                    
                    string displayAppType = "YURTTA KALAN ÖĞRENCİ";
                    if (appType == "YURTTA_KALMAYAN")
                        displayAppType = "YURTTA KALMAYAN (Hane Geliri 3 Asgari Ücreti Aşmayan)";
                    AddTableRow(table, "Başvuru / Hak Sahibi Türü", displayAppType);

                    body.Append(table);
                    body.Append(CreateParagraph("", 14)); // Boşluk

                    // 3. TAAHHÜT METNİ VE MADDELER
                    body.Append(CreateParagraph("TAAHHÜTNAME HÜKÜMLERİ VE ŞARTLARI", 22, true, JustificationValues.Left, "003366"));

                    var articles = new[]
                    {
                        "1. İŞKUR Gençlik Programı Usul ve Esasları kapsamında belirlenen tüm yükümlülükleri, program kurallarını ve kurum yönetmeliklerini eksiksiz şekilde yerine getireceğimi,",
                        "2. Başvuru esnasında beyan ettiğim ikametgâh, yurt barınma durumu ve hane halkı gelir durumuma ilişkin belgelerin doğru ve gerçeğe uygun olduğunu, aynı hanede ikamet edenlerin net gelir toplamının yasal sınır olan 3 (üç) asgari ücreti aşmadığını (veya resmi öğrenci yurdunda barındığımı),",
                        "3. Program kapsamında üniversite/kurum tarafından tarafıma tebliğ edilen çalışma gün, saat ve görev yerlerine titizlikle riayet edeceğimi, haklı bir mazeret bildirmeksizin ve belgelemeksizin devamsızlık yapmayacağımı,",
                        "4. Program süresince zorunlu Genel Sağlık Sigortası (GSS) ve İş Kazası - Meslek Hastalığı sigorta primlerimin İŞKUR tarafından karşılanacağını bildiğimi,",
                        "5. Program süresince herhangi bir örgün sigortalı işte çalışmaya başlamam, öğrencilik durumumun sona ermesi (mezuniyet, kayıt dondurma vb.) ya da gelir şartımın değişmesi durumunda 3 (üç) iş günü içinde durumu derhal Üniversite İŞKUR Koordinatörlüğüne bildireceğimi,",
                        "6. Gerçeğe aykırı beyanda bulunduğumun, eksik/sahte evrak ibraz ettiğimin veya haksız ödeme aldığımın tespit edilmesi durumunda; hakkımda adli ve idari işlem başlatılmasını ve tarafıma yersiz yapılan tüm ödemeleri yasal faiziyle birlikte defaten iade etmeyi kabul, beyan ve taahhüt ederim."
                    };

                    foreach (var article in articles)
                    {
                        body.Append(CreateParagraph(article, 20, false, JustificationValues.Both, "111827", false, 140));
                    }

                    body.Append(CreateParagraph("", 16));

                    // 4. İMZA ALANI TABLOSU
                    var signTable = new Table();
                    var signTablePr = new TableProperties(
                        new TableBorders(
                            new TopBorder { Val = BorderValues.None },
                            new BottomBorder { Val = BorderValues.None },
                            new LeftBorder { Val = BorderValues.None },
                            new RightBorder { Val = BorderValues.None },
                            new InsideHorizontalBorder { Val = BorderValues.None },
                            new InsideVerticalBorder { Val = BorderValues.None }
                        ),
                        new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct }
                    );
                    signTable.AppendChild(signTablePr);

                    var signRow = new TableRow();

                    // Sol Hücre: Boş/Tarih
                    var leftCell = new TableCell(
                        new TableCellProperties(new TableCellWidth { Type = TableWidthUnitValues.Pct, Width = "2500" }),
                        new Paragraph(new Run(new Text($"Tarih: {DateTime.Now:dd.MM.yyyy}")) { RunProperties = new RunProperties(new FontSize { Val = "20" }) })
                    );

                    // Sağ Hücre: İmza Alanı
                    var rightCell = new TableCell(
                        new TableCellProperties(new TableCellWidth { Type = TableWidthUnitValues.Pct, Width = "2500" }),
                        new Paragraph(new Run(new Text("TAAHHÜT EDEN (KATILIMCI)")) { RunProperties = new RunProperties(new Bold(), new FontSize { Val = "20" }) }) { ParagraphProperties = new ParagraphProperties(new Justification { Val = JustificationValues.Center }) },
                        new Paragraph(new Run(new Text(string.IsNullOrWhiteSpace(fullName) ? "Ad Soyad: ......................................." : $"Ad Soyad: {fullName}")) { RunProperties = new RunProperties(new FontSize { Val = "20" }) }) { ParagraphProperties = new ParagraphProperties(new Justification { Val = JustificationValues.Center }) },
                        new Paragraph(new Run(new Text("İmza: ...........................................")) { RunProperties = new RunProperties(new FontSize { Val = "20" }) }) { ParagraphProperties = new ParagraphProperties(new Justification { Val = JustificationValues.Center }) }
                    );

                    signRow.Append(leftCell);
                    signRow.Append(rightCell);
                    signTable.Append(signRow);
                    body.Append(signTable);

                    body.Append(CreateParagraph("", 20));

                    // 5. ÖNEMLİ DİPNOT (HER SAYFA ISLAK İMZA UYARISI)
                    var warningBorderPr = new ParagraphProperties(
                        new ParagraphBorders(
                            new TopBorder { Val = BorderValues.Single, Size = 12, Color = "D32F2F" },
                            new BottomBorder { Val = BorderValues.Single, Size = 12, Color = "D32F2F" },
                            new LeftBorder { Val = BorderValues.Single, Size = 12, Color = "D32F2F" },
                            new RightBorder { Val = BorderValues.Single, Size = 12, Color = "D32F2F" }
                        ),
                        new Shading { Val = ShadingPatternValues.Clear, Fill = "FFF3CD" },
                        new SpacingBetweenLines { Before = "120", After = "120" }
                    );

                    var warningP = new Paragraph(warningBorderPr);
                    var warnRun1 = new Run(new Text("ÖNEMLİ ZORUNLULUK: "))
                    {
                        RunProperties = new RunProperties(new Bold(), new Color { Val = "D32F2F" }, new FontSize { Val = "20" })
                    };
                    var warnRun2 = new Run(new Text("İŞKUR Gençlik Programı mevzuatı gereği, bu taahhütnamenin çıktısı alındıktan sonra HER SAYFASININ ALTINDAKİ İLGİLİ ALANLAR ISLAK İMZALI / PARAFLI OLMAK ZORUNDADIR. Islak imzalanmış belgenin taranarak sisteme yüklenmesi gerekmektedir."))
                    {
                        RunProperties = new RunProperties(new Color { Val = "856404" }, new FontSize { Val = "19" })
                    };
                    warningP.Append(warnRun1);
                    warningP.Append(warnRun2);
                    body.Append(warningP);

                    body.Append(sectionProps);
                    mainPart.Document.Save();
                }

                return memoryStream.ToArray();
            }
        }

        private static Paragraph CreateParagraph(string text, int fontSizeHalfPt, bool isBold = false, JustificationValues? align = null, string hexColor = "000000", bool underline = false, int spaceAfter = 60)
        {
            var p = new Paragraph();
            var pPr = new ParagraphProperties(new Justification { Val = align ?? JustificationValues.Left });
            if (spaceAfter > 0)
            {
                pPr.Append(new SpacingBetweenLines { After = spaceAfter.ToString() });
            }
            p.Append(pPr);

            var run = new Run();
            var rPr = new RunProperties();
            rPr.Append(new RunFonts { Ascii = "Arial", HighAnsi = "Arial" });
            rPr.Append(new FontSize { Val = fontSizeHalfPt.ToString() });
            rPr.Append(new Color { Val = hexColor });
            if (isBold) rPr.Append(new Bold());
            if (underline) rPr.Append(new Underline { Val = UnderlineValues.Single });

            run.Append(rPr);
            run.Append(new Text(text));
            p.Append(run);

            return p;
        }

        private static void AddTableRow(Table table, string label, string value)
        {
            var row = new TableRow();

            var cell1 = new TableCell(
                new TableCellProperties(
                    new TableCellWidth { Type = TableWidthUnitValues.Pct, Width = "1800" },
                    new Shading { Val = ShadingPatternValues.Clear, Fill = "F1F5F9" }
                ),
                new Paragraph(
                    new ParagraphProperties(new SpacingBetweenLines { Before = "60", After = "60" }),
                    new Run(
                        new RunProperties(new Bold(), new FontSize { Val = "20" }, new Color { Val = "1E293B" }),
                        new Text(label)
                    )
                )
            );

            var cell2 = new TableCell(
                new TableCellProperties(
                    new TableCellWidth { Type = TableWidthUnitValues.Pct, Width = "3200" }
                ),
                new Paragraph(
                    new ParagraphProperties(new SpacingBetweenLines { Before = "60", After = "60" }),
                    new Run(
                        new RunProperties(new FontSize { Val = "20" }, new Color { Val = "0F172A" }),
                        new Text(value)
                    )
                )
            );

            row.Append(cell1);
            row.Append(cell2);
            table.Append(row);
        }
    }
}
