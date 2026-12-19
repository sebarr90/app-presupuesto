using System.Globalization;
using System.IO;
using System.Text;
using ClosedXML.Excel;
using PresuElec.Data;
using PresuElec.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using WpfImaging = System.Windows.Media.Imaging;
using WpfMedia = System.Windows.Media;

namespace PresuElec.Services;

public static class Empresa
{
    public static string Nombre => Repo.GetConfig("empresa_nombre", "Mi Empresa Eléctrica");
    public static string Giro => Repo.GetConfig("empresa_giro", "");
    public static string Rut => Repo.GetConfig("empresa_rut", "");
    public static string Direccion => Repo.GetConfig("empresa_direccion", "");
    public static string Comuna => Repo.GetConfig("empresa_comuna", "");
    public static string Telefono => Repo.GetConfig("empresa_telefono", "");
    public static string Email => Repo.GetConfig("empresa_email", "");
    public static string Web => Repo.GetConfig("empresa_web", "");
    public static string Logo => Repo.GetConfig("empresa_logo", "");
    public static int ValidezDias
    {
        get
        {
            var s = Repo.GetConfig("presupuesto_validez", "15");
            return int.TryParse(s, out var n) ? n : 15;
        }
    }
}

public static class Formato
{
    public static readonly CultureInfo Cl = CultureInfo.GetCultureInfo("es-CL");

    public static string Moneda(decimal v) => v.ToString("C0", Cl);
    public static string Numero(decimal v) => v.ToString("N2", Cl);
    public static string Cantidad(decimal v) => v.ToString("N2", Cl);
}

public static class ExportService
{
    // ---------------- PDF ----------------

    private static class Paleta
    {
        public static readonly Color Texto = Color.FromHex("#1F2937");
        public static readonly Color Tenue = Color.FromHex("#5B6775");
        public static readonly Color Barra = Color.FromHex("#E8EDF3");
        public static readonly Color BordeBarra = Color.FromHex("#BFC9D6");
        public static readonly Color Borde = Color.FromHex("#D5DCE5");
        public static readonly Color FilaBorde = Color.FromHex("#E3E8EE");
        public static readonly Color TotalFondo = Color.FromHex("#FFF2CC");
        public static readonly Color TotalBorde = Color.FromHex("#D6B656");
        public static readonly Color PieFondo = Color.FromHex("#F3F6F9");
    }

    public static void ExportPdf(Proyecto p, string clienteNombre, string path)
    {
        // La marca de agua se prepara una sola vez y se reutiliza en todas las páginas.
        var marcaAgua = CrearMarcaAgua();

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.2f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(8).FontFamily("Lato").FontColor(Paleta.Texto));

                page.Background().Element(c => MarcaAgua(c, marcaAgua));
                page.Header().Element(c => Cabecera(c, p));
                page.Content().PaddingTop(8).Element(c => Contenido(c, p, clienteNombre));
                page.Footer().Element(Pie);
            });
        }).GeneratePdf(path);
    }

    private static void MarcaAgua(IContainer c, byte[]? bytes)
    {
        if (bytes is null) return;

        // Solo se fija el ancho: el alto lo determina la proporción del logo,
        // así el bloque queda centrado de verdad en la página.
        c.AlignCenter().AlignMiddle().Width(460).Image(bytes).FitArea();
    }

    private static byte[]? CrearMarcaAgua()
    {
        var ruta = Empresa.Logo;
        if (string.IsNullOrWhiteSpace(ruta) || !File.Exists(ruta)) return null;

        try
        {
            using var stream = File.OpenRead(ruta);
            var decoder = WpfImaging.BitmapDecoder.Create(
                stream,
                WpfImaging.BitmapCreateOptions.PreservePixelFormat,
                WpfImaging.BitmapCacheOption.OnLoad);

            var frame = decoder.Frames[0];
            var convertido = new WpfImaging.FormatConvertedBitmap(
                frame, WpfMedia.PixelFormats.Bgra32, null, 0);

            var ancho = convertido.PixelWidth;
            var alto = convertido.PixelHeight;
            var stride = ancho * 4;
            var pixeles = new byte[stride * alto];
            convertido.CopyPixels(pixeles, stride, 0);

            // El logo se usa como marca de agua: se conserva su forma y se baja
            // la opacidad para que el contenido siga siendo legible.
            for (var i = 3; i < pixeles.Length; i += 4)
                pixeles[i] = (byte)(pixeles[i] * 0.07);

            var marca = WpfImaging.BitmapSource.Create(
                ancho, alto, 96, 96, WpfMedia.PixelFormats.Bgra32, null, pixeles, stride);

            var encoder = new WpfImaging.PngBitmapEncoder();
            encoder.Frames.Add(WpfImaging.BitmapFrame.Create(marca));

            using var salida = new MemoryStream();
            encoder.Save(salida);
            return salida.ToArray();
        }
        catch
        {
            // Si el archivo no es una imagen válida, el documento se genera sin marca de agua.
            return null;
        }
    }

    private static void Cabecera(IContainer c, Proyecto p)
    {
        c.Column(col =>
        {
            col.Item().Row(row =>
            {
                row.RelativeItem().Column(t =>
                {
                    t.Item().Row(r =>
                    {
                        r.AutoItem().Text("PRESUPUESTO").FontSize(20).Bold();
                        r.ConstantItem(6);
                        r.AutoItem().AlignMiddle()
                            .Border(0.8f).BorderColor(Paleta.BordeBarra)
                            .PaddingHorizontal(5).PaddingVertical(2)
                            .Text("ORIGINAL").FontSize(6.5f).Bold().FontColor(Paleta.Tenue);
                    });
                    t.Item().PaddingTop(1).Text("DOCUMENTO DE COTIZACIÓN")
                        .FontSize(6.5f).FontColor(Paleta.Tenue).LetterSpacing(0.08f);
                });

                row.ConstantItem(150).Column(right =>
                {
                    right.Item().AlignRight().Text("FOLIO").FontSize(6.5f).Bold().FontColor(Paleta.Tenue);
                    right.Item().AlignRight().Text($"N° {p.Id:0000}").FontSize(21).Bold();
                });
            });

            col.Item().PaddingTop(6).LineHorizontal(1.6f).LineColor(Paleta.Texto);
        });
    }

    private static void Contenido(IContainer c, Proyecto p, string clienteNombre)
    {
        c.Column(col =>
        {
            col.Spacing(8);

            col.Item().Element(x => Seccion(x, "1. DATOS DEL CLIENTE / OBRA", body =>
            {
                body.Column(f =>
                {
                    f.Spacing(3);
                    f.Item().Row(r =>
                    {
                        r.RelativeItem().Element(x => Campo(x, "Cliente / R. Social", clienteNombre));
                        r.ConstantItem(14);
                        r.RelativeItem().Element(x => Campo(x, "Proyecto / Obra", p.Nombre));
                    });
                    f.Item().Row(r =>
                    {
                        r.RelativeItem().Element(x => Campo(x, "Dirección", p.Direccion));
                        r.ConstantItem(14);
                        r.RelativeItem().Element(x => Campo(x, "Comuna", p.Comuna));
                    });
                    f.Item().Row(r =>
                    {
                        r.RelativeItem().Element(x => Campo(x, "Fecha", p.Fecha));
                        r.ConstantItem(14);
                        r.RelativeItem().Element(x => Campo(x, "Validez", $"{Empresa.ValidezDias} días"));
                    });
                    f.Item().Row(r =>
                    {
                        r.RelativeItem().Element(x => Campo(x, "Estado", p.Estado));
                        r.ConstantItem(14);
                        r.RelativeItem().Element(x => Campo(x, "Elaborado por", p.ElaboradoPor));
                    });
                });
            }));

            col.Item().Element(x => Seccion(x, "2. DETALLE DEL PRESUPUESTO", body => Detalle(body, p)));

            col.Item().ShowEntire().Element(x => Seccion(x, "3. RESUMEN DE TOTALES", body =>
            {
                body.Column(t =>
                {
                    t.Spacing(5);
                    t.Item().Row(r =>
                    {
                        r.RelativeItem().Element(x => CajaTotal(x, "COSTO DIRECTO", Formato.Moneda(p.CostoDirecto)));
                        r.ConstantItem(6);
                        r.RelativeItem().Element(x => CajaTotal(x, $"GASTOS GENERALES ({p.PctGg:N1}%)", Formato.Moneda(p.GastosGenerales)));
                        r.ConstantItem(6);
                        r.RelativeItem().Element(x => CajaTotal(x, $"UTILIDAD ({p.PctUtilidad:N1}%)", Formato.Moneda(p.Utilidad)));
                    });
                    t.Item().Row(r =>
                    {
                        r.RelativeItem().Element(x => CajaTotal(x, "SUBTOTAL", Formato.Moneda(p.Subtotal)));
                        r.ConstantItem(6);
                        r.RelativeItem().Element(x => CajaTotal(x, $"IVA ({p.PctIva:N0}%)", Formato.Moneda(p.Iva)));
                        r.ConstantItem(6);
                        r.RelativeItem().Element(x => CajaTotal(x, "TOTAL", Formato.Moneda(p.Total), true));
                    });
                    t.Item().AlignRight().Text("Valores en pesos chilenos (CLP)")
                        .FontSize(6.5f).FontColor(Paleta.Tenue);
                });
            }));

            col.Item().EnsureSpace(70).Element(x => Seccion(x, "4. OBSERVACIONES Y CONDICIONES", body =>
            {
                body.Column(t =>
                {
                    t.Spacing(3);
                    if (!string.IsNullOrWhiteSpace(p.Notas))
                        t.Item().Text(p.Notas).FontSize(8).LineHeight(1.2f);
                    else
                        t.Item().Text("Sin observaciones.").FontSize(8).Italic().FontColor(Paleta.Tenue);

                    t.Item().PaddingTop(2).Text("Condiciones comerciales").FontSize(7).Bold();
                    Bullet(t, $"Oferta válida por {Empresa.ValidezDias} días desde la fecha de emisión.");
                    Bullet(t, "Valores expresados en pesos chilenos (CLP).");
                    Bullet(t, "Los trabajos adicionales no incluidos en este detalle se cotizan por separado.");
                    Bullet(t, "Plazo de ejecución y forma de pago según acuerdo con el cliente.");
                });
            }));

            col.Item().ShowEntire().Element(x => Seccion(x, "5. FIRMAS Y CONFORMIDAD", body =>
            {
                body.Row(r =>
                {
                    r.RelativeItem().Column(f =>
                    {
                        f.Item().PaddingTop(22).AlignCenter().Text("Firma / Timbre")
                            .FontSize(6.5f).Italic().FontColor(Paleta.Tenue);
                        f.Item().PaddingTop(2).LineHorizontal(0.7f).LineColor(Paleta.Tenue)
                            .LineDashPattern(new[] { 1.2f, 1.8f }, Unit.Point);
                        f.Item().PaddingTop(8).Text("ELABORADO POR:").FontSize(6.5f).Bold();
                        f.Item().Text(string.IsNullOrWhiteSpace(p.ElaboradoPor) ? "—" : p.ElaboradoPor)
                            .FontSize(8.5f);
                        f.Item().PaddingTop(5).Element(x => LineaCampo(x, "RUT / CARGO:", 46));
                    });

                    r.ConstantItem(24);

                    r.RelativeItem().Column(f =>
                    {
                        f.Item().Text("Declaro recibir y aprobar el presupuesto detallado en este documento.")
                            .FontSize(7).Italic().FontColor(Paleta.Tenue);
                        f.Item().PaddingTop(4).AlignCenter().Text("Firma / V°B° Cliente")
                            .FontSize(6.5f).Italic().FontColor(Paleta.Tenue);
                        f.Item().PaddingTop(2).LineHorizontal(0.7f).LineColor(Paleta.Tenue)
                            .LineDashPattern(new[] { 1.2f, 1.8f }, Unit.Point);
                        f.Item().PaddingTop(8).Element(x => LineaCampo(x, "NOMBRE:", 42));
                        f.Item().PaddingTop(4).Element(x => LineaCampo(x, "RUT:", 42));
                        f.Item().PaddingTop(4).Element(x => LineaCampo(x, "FECHA:", 42));
                    });
                });
            }));
        });
    }

    private static void Seccion(IContainer c, string titulo, Action<IContainer> contenido)
    {
        c.Border(0.7f).BorderColor(Paleta.Borde).Column(col =>
        {
            col.Item()
                .Background(Paleta.Barra)
                .BorderBottom(0.7f).BorderColor(Paleta.BordeBarra)
                .PaddingVertical(3.5f).PaddingHorizontal(6)
                .Text(titulo).FontSize(8).Bold().FontColor(Paleta.Texto);

            col.Item().Padding(6).Element(contenido);
        });
    }

    private static void Campo(IContainer c, string etiqueta, string? valor)
    {
        c.Row(r =>
        {
            r.ConstantItem(78).AlignBottom().Text(etiqueta).FontSize(7).Bold();
            r.ConstantItem(4);
            r.RelativeItem().AlignBottom().Element(x =>
            {
                if (string.IsNullOrWhiteSpace(valor))
                {
                    x.PaddingBottom(2)
                        .LineHorizontal(0.6f).LineColor(Paleta.Borde)
                        .LineDashPattern(new[] { 1.2f, 1.8f }, Unit.Point);
                }
                else
                {
                    x.PaddingBottom(1).Text(valor.Trim()).FontSize(8.5f);
                }
            });
        });
    }

    private static void Detalle(IContainer c, Proyecto p)
    {
        if (p.Items.Count == 0)
        {
            c.PaddingVertical(6).Text("Sin partidas registradas.")
                .FontSize(8).Italic().FontColor(Paleta.Tenue);
            return;
        }

        c.Table(table =>
        {
            table.ColumnsDefinition(cols =>
            {
                cols.ConstantColumn(18);
                cols.ConstantColumn(58);
                cols.RelativeColumn();
                cols.ConstantColumn(26);
                cols.ConstantColumn(36);
                cols.ConstantColumn(62);
                cols.ConstantColumn(68);
            });

            table.Header(h =>
            {
                h.Cell().Element(Head).Text("#").FontSize(7).Bold();
                h.Cell().Element(Head).Text("CÓDIGO").FontSize(7).Bold();
                h.Cell().Element(Head).Text("DESCRIPCIÓN").FontSize(7).Bold();
                h.Cell().Element(Head).AlignRight().Text("UN.").FontSize(7).Bold();
                h.Cell().Element(Head).AlignRight().Text("CANT.").FontSize(7).Bold();
                h.Cell().Element(Head).AlignRight().Text("P. UNIT.").FontSize(7).Bold();
                h.Cell().Element(Head).AlignRight().Text("TOTAL").FontSize(7).Bold();
            });

            var n = 1;
            foreach (var i in p.Items)
            {
                table.Cell().Element(Body).ShowEntire().Text(n.ToString()).FontSize(7.5f);
                table.Cell().Element(Body).ShowEntire().Text(i.Codigo).FontSize(7.5f);
                table.Cell().Element(Body).ShowEntire().Text(i.Descripcion).FontSize(7.5f);
                table.Cell().Element(Body).ShowEntire().AlignRight().Text(i.Unidad).FontSize(7.5f);
                table.Cell().Element(Body).ShowEntire().AlignRight().Text(Formato.Cantidad(i.Cantidad)).FontSize(7.5f);
                table.Cell().Element(Body).ShowEntire().AlignRight().Text(Formato.Moneda(i.PrecioUnitario)).FontSize(7.5f);
                table.Cell().Element(Body).ShowEntire().AlignRight().Text(Formato.Moneda(i.Subtotal)).FontSize(7.5f);
                n++;
            }
        });
    }

    private static void CajaTotal(IContainer c, string etiqueta, string valor, bool destacar = false)
    {
        c.Background(destacar ? Paleta.TotalFondo : Colors.White)
            .Border(0.7f).BorderColor(destacar ? Paleta.TotalBorde : Paleta.Borde)
            .Padding(5)
            .Column(col =>
            {
                col.Item().Text(etiqueta).FontSize(6.3f).Bold().FontColor(Paleta.Tenue);
                col.Item().PaddingTop(2).Text(valor)
                    .FontSize(destacar ? 13 : 11).Bold().FontColor(Paleta.Texto);
            });
    }

    private static void Bullet(ColumnDescriptor c, string texto)
    {
        c.Item().Row(r =>
        {
            r.ConstantItem(9).Text("•").FontSize(8).FontColor(Paleta.Tenue);
            r.RelativeItem().Text(texto).FontSize(7.5f).LineHeight(1.15f);
        });
    }

    private static void LineaCampo(IContainer c, string etiqueta, float anchoEtiqueta)
    {
        c.Row(r =>
        {
            r.ConstantItem(anchoEtiqueta).AlignBottom().Text(etiqueta).FontSize(6.5f).Bold();
            r.RelativeItem().AlignBottom().PaddingBottom(1)
                .LineHorizontal(0.6f).LineColor(Paleta.Borde)
                .LineDashPattern(new[] { 1.2f, 1.8f }, Unit.Point);
        });
    }

    private static void Pie(IContainer c)
    {
        c.PaddingTop(6).Column(col =>
        {
            col.Item()
                .Border(0.7f).BorderColor(Paleta.Borde)
                .Background(Paleta.PieFondo)
                .Padding(6)
                .Row(row =>
                {
                    row.RelativeItem().Column(x =>
                    {
                        x.Item().Text(Empresa.Nombre).FontSize(9).Bold();
                        if (!string.IsNullOrWhiteSpace(Empresa.Giro))
                            x.Item().Text(Empresa.Giro).FontSize(6.8f).FontColor(Paleta.Tenue);
                    });

                    row.ConstantItem(12);

                    row.RelativeItem().Column(x =>
                    {
                        var primera = new List<string>();
                        if (!string.IsNullOrWhiteSpace(Empresa.Rut)) primera.Add("RUT " + Empresa.Rut);
                        var direccion = string.Join(", ", new[] { Empresa.Direccion, Empresa.Comuna }
                            .Where(s => !string.IsNullOrWhiteSpace(s)));
                        if (!string.IsNullOrWhiteSpace(direccion)) primera.Add(direccion);
                        if (primera.Count > 0)
                            x.Item().AlignRight().Text(string.Join(" · ", primera))
                                .FontSize(6.8f).FontColor(Paleta.Tenue);

                        var segunda = new List<string>();
                        if (!string.IsNullOrWhiteSpace(Empresa.Telefono)) segunda.Add("Contacto: " + Empresa.Telefono);
                        if (!string.IsNullOrWhiteSpace(Empresa.Email)) segunda.Add(Empresa.Email);
                        if (!string.IsNullOrWhiteSpace(Empresa.Web)) segunda.Add(Empresa.Web);
                        if (segunda.Count > 0)
                            x.Item().AlignRight().Text(string.Join(" · ", segunda))
                                .FontSize(6.8f).FontColor(Paleta.Tenue);
                    });
                });

            col.Item().PaddingTop(3).Row(row =>
            {
                row.RelativeItem().Text("Documento generado con VM Electric · Valores en pesos chilenos (CLP)")
                    .FontSize(6).FontColor(Paleta.Tenue);
                row.ConstantItem(90).AlignRight().Text(x =>
                {
                    x.Span("Página ").FontSize(6).FontColor(Paleta.Tenue);
                    x.CurrentPageNumber().FontSize(6).FontColor(Paleta.Tenue);
                    x.Span(" de ").FontSize(6).FontColor(Paleta.Tenue);
                    x.TotalPages().FontSize(6).FontColor(Paleta.Tenue);
                });
            });
        });
    }

    private static IContainer Head(IContainer c) =>
        c.Background(Paleta.Barra).BorderBottom(0.8f).BorderColor(Paleta.BordeBarra)
            .PaddingVertical(4).PaddingHorizontal(3);

    private static IContainer Body(IContainer c) =>
        c.BorderBottom(0.5f).BorderColor(Paleta.FilaBorde)
            .PaddingVertical(3.5f).PaddingHorizontal(3);

    // ---------------- Excel ----------------

    public static void ExportExcel(Proyecto p, string clienteNombre, string path)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Presupuesto");

        ws.Column("A").Width = 6;
        ws.Column("B").Width = 13;
        ws.Column("C").Width = 48;
        ws.Column("D").Width = 8;
        ws.Column("E").Width = 10;
        ws.Column("F").Width = 15;
        ws.Column("G").Width = 16;

        ws.Cell("A1").Value = Empresa.Nombre;
        ws.Range("A1:G1").Merge();
        ws.Cell("A1").Style.Font.Bold = true;
        ws.Cell("A1").Style.Font.FontSize = 16;
        ws.Cell("A1").Style.Font.FontColor = XLColor.FromHtml("#1F2937");

        var info = new List<string>();
        if (!string.IsNullOrWhiteSpace(Empresa.Rut)) info.Add("RUT: " + Empresa.Rut);
        if (!string.IsNullOrWhiteSpace(Empresa.Direccion)) info.Add(Empresa.Direccion + (string.IsNullOrWhiteSpace(Empresa.Comuna) ? "" : ", " + Empresa.Comuna));
        var contacto = string.Join("  ·  ", new[] { Empresa.Telefono, Empresa.Email }.Where(x => !string.IsNullOrWhiteSpace(x)));
        if (!string.IsNullOrWhiteSpace(contacto)) info.Add(contacto);
        ws.Cell("A2").Value = string.Join("  |  ", info);
        ws.Range("A2:G2").Merge();
        ws.Cell("A2").Style.Font.FontSize = 9;
        ws.Cell("A2").Style.Font.FontColor = XLColor.Gray;

        ws.Cell("A4").Value = "PRESUPUESTO";
        ws.Range("A4:G4").Merge();
        ws.Cell("A4").Style.Font.Bold = true;
        ws.Cell("A4").Style.Font.FontSize = 18;
        ws.Cell("A4").Style.Font.FontColor = XLColor.FromHtml("#1F2937");
        ws.Range("A4:G4").Style.Border.BottomBorder = XLBorderStyleValues.Medium;
        ws.Range("A4:G4").Style.Border.BottomBorderColor = XLColor.FromHtml("#1F2937");

        ws.Cell("A5").Value = "N°";
        ws.Cell("B5").Value = p.Id.ToString("0000");
        ws.Cell("A6").Value = "Fecha";
        ws.Cell("B6").Value = p.Fecha;
        ws.Cell("A7").Value = "Cliente";
        ws.Cell("B7").Value = clienteNombre;
        ws.Range("B7:G7").Merge();
        ws.Cell("A8").Value = "Proyecto";
        ws.Cell("B8").Value = p.Nombre;
        ws.Range("B8:G8").Merge();
        ws.Cell("A9").Value = "Dirección";
        ws.Cell("B9").Value = string.Join(", ", new[] { p.Direccion, p.Comuna }.Where(s => !string.IsNullOrWhiteSpace(s)));
        ws.Range("B9:G9").Merge();

        var header = 11;
        if (!string.IsNullOrWhiteSpace(p.ElaboradoPor))
        {
            ws.Cell("A10").Value = "Elaborado por";
            ws.Cell("B10").Value = p.ElaboradoPor;
            ws.Range("B10:G10").Merge();
            header = 12;
        }
        ws.Range($"A5:A{header - 1}").Style.Font.Bold = true;
        string[] titulos = { "#", "Código", "Descripción", "Un.", "Cant.", "P. Unitario", "Total" };
        for (int i = 0; i < titulos.Length; i++)
        {
            var cell = ws.Cell(header, i + 1);
            cell.Value = titulos[i];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.FromHtml("#1F2937");
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#E8EDF3");
            cell.Style.Alignment.Horizontal = i >= 4 ? XLAlignmentHorizontalValues.Right : XLAlignmentHorizontalValues.Left;
            cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            cell.Style.Border.BottomBorderColor = XLColor.FromHtml("#BFC9D6");
        }

        var fila = header + 1;
        var n = 1;
        foreach (var i in p.Items)
        {
            ws.Cell(fila, 1).Value = n++;
            ws.Cell(fila, 2).Value = i.Codigo;
            ws.Cell(fila, 3).Value = i.Descripcion;
            ws.Cell(fila, 4).Value = i.Unidad;
            ws.Cell(fila, 5).Value = i.Cantidad;
            ws.Cell(fila, 6).Value = i.PrecioUnitario;
            ws.Cell(fila, 7).FormulaA1 = $"=E{fila}*F{fila}";
            ws.Cell(fila, 5).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(fila, 6).Style.NumberFormat.Format = "$#,##0";
            ws.Cell(fila, 7).Style.NumberFormat.Format = "$#,##0";
            ws.Range(fila, 1, fila, 7).Style.Border.BottomBorder = XLBorderStyleValues.Hair;
            fila++;
        }

        var lastItem = fila - 1;
        fila += 1;

        void Total(string etiqueta, decimal valor, bool bold = false)
        {
            ws.Cell(fila, 6).Value = etiqueta;
            ws.Cell(fila, 6).Style.Font.Bold = bold;
            ws.Cell(fila, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            ws.Cell(fila, 7).Value = valor;
            ws.Cell(fila, 7).Style.NumberFormat.Format = "$#,##0";
            ws.Cell(fila, 7).Style.Font.Bold = bold;
            ws.Cell(fila, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            fila++;
        }

        Total("Costo directo", p.CostoDirecto);
        if (p.PctGg != 0) Total($"Gastos generales ({p.PctGg:N1}%)", p.GastosGenerales);
        if (p.PctUtilidad != 0) Total($"Utilidad ({p.PctUtilidad:N1}%)", p.Utilidad);
        Total("Subtotal", p.Subtotal, true);
        Total($"IVA ({p.PctIva:N0}%)", p.Iva);
        ws.Cell(fila, 6).Value = "TOTAL";
        ws.Cell(fila, 6).Style.Font.Bold = true;
        ws.Cell(fila, 6).Style.Font.FontSize = 12;
        ws.Cell(fila, 6).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        ws.Cell(fila, 7).Value = p.Total;
        ws.Cell(fila, 7).Style.NumberFormat.Format = "$#,##0";
        ws.Cell(fila, 7).Style.Font.Bold = true;
        ws.Cell(fila, 7).Style.Font.FontSize = 12;
        ws.Cell(fila, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        var rangoTotal = ws.Range(fila, 6, fila, 7);
        rangoTotal.Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF2CC");
        rangoTotal.Style.Border.TopBorder = XLBorderStyleValues.Thin;
        rangoTotal.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        rangoTotal.Style.Border.LeftBorder = XLBorderStyleValues.Thin;
        rangoTotal.Style.Border.RightBorder = XLBorderStyleValues.Thin;
        rangoTotal.Style.Border.TopBorderColor = XLColor.FromHtml("#D6B656");
        rangoTotal.Style.Border.BottomBorderColor = XLColor.FromHtml("#D6B656");
        rangoTotal.Style.Border.LeftBorderColor = XLColor.FromHtml("#D6B656");
        rangoTotal.Style.Border.RightBorderColor = XLColor.FromHtml("#D6B656");
        fila += 2;

        if (!string.IsNullOrWhiteSpace(p.Notas))
        {
            ws.Cell(fila, 1).Value = "Observaciones";
            ws.Cell(fila, 1).Style.Font.Bold = true;
            ws.Range(fila, 1, fila, 7).Merge();
            fila++;
            ws.Cell(fila, 1).Value = p.Notas;
            ws.Range(fila, 1, fila, 7).Merge();
            ws.Cell(fila, 1).Style.Alignment.WrapText = true;
        }

        ws.SheetView.FreezeRows(header);
        wb.SaveAs(path);
    }

    // ---------------- CSV presupuesto ----------------

    public static void ExportCsv(Proyecto p, string clienteNombre, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("sep=;");
        sb.AppendLine($"Presupuesto;{p.Id:0000}");
        sb.AppendLine($"Fecha;{p.Fecha}");
        sb.AppendLine($"Cliente;{Csv(clienteNombre)}");
        sb.AppendLine($"Proyecto;{Csv(p.Nombre)}");
        sb.AppendLine($"Direccion;{Csv(string.Join(", ", new[] { p.Direccion, p.Comuna }.Where(s => !string.IsNullOrWhiteSpace(s))))}");
        if (!string.IsNullOrWhiteSpace(p.ElaboradoPor))
            sb.AppendLine($"ElaboradoPor;{Csv(p.ElaboradoPor)}");
        sb.AppendLine();
        sb.AppendLine("#;Codigo;Descripcion;Unidad;Cantidad;PrecioUnitario;Total");
        var n = 1;
        foreach (var i in p.Items)
            sb.AppendLine($"{n++};{Csv(i.Codigo)};{Csv(i.Descripcion)};{Csv(i.Unidad)};{i.Cantidad};{i.PrecioUnitario};{i.Subtotal}");
        sb.AppendLine();
        sb.AppendLine($";;;;Costo directo;{p.CostoDirecto}");
        sb.AppendLine($";;;;Gastos generales ({p.PctGg}%);{p.GastosGenerales}");
        sb.AppendLine($";;;;Utilidad ({p.PctUtilidad}%);{p.Utilidad}");
        sb.AppendLine($";;;;Subtotal;{p.Subtotal}");
        sb.AppendLine($";;;;IVA ({p.PctIva}%);{p.Iva}");
        sb.AppendLine($";;;;TOTAL;{p.Total}");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    private static string Csv(string s)
    {
        if (s.Contains(';') || s.Contains('"') || s.Contains('\n'))
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }

    // ---------------- Lista de precios (CSV) ----------------

    public static void ExportPreciosCsv(string tipo, IEnumerable<PrecioItem> items, string path)
    {
        var sb = new StringBuilder();
        sb.AppendLine("sep=;");
        sb.AppendLine("Codigo;Nombre;Categoria;Unidad;Precio;Notas");
        foreach (var i in items)
            sb.AppendLine($"{Csv(i.Codigo)};{Csv(i.Nombre)};{Csv(i.Categoria)};{Csv(i.Unidad)};{i.Precio};{Csv(i.Notas)}");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    public static int ImportPreciosCsv(string tipo, string path)
    {
        var lineas = File.ReadAllLines(path, Encoding.UTF8);
        if (lineas.Length == 0) return 0;

        var sep = lineas.Any(l => l.Contains(';')) ? ';' : ',';
        var importados = 0;
        var esPrimera = true;

        foreach (var linea in lineas)
        {
            if (string.IsNullOrWhiteSpace(linea)) continue;
            if (linea.StartsWith("sep=")) continue;
            var campos = ParseCsv(linea, sep);
            if (campos.Count < 2) continue;

            if (esPrimera)
            {
                esPrimera = false;
                var h = campos[0].Trim().ToLowerInvariant();
                if (h is "codigo" or "código" or "cod") continue;
            }

            string Get(int i) => i < campos.Count ? campos[i].Trim() : "";

            var precioTexto = Get(4).Replace("$", "").Replace(" ", "").Replace(".", "").Replace(',', '.');
            decimal.TryParse(precioTexto, NumberStyles.Any, CultureInfo.InvariantCulture, out var precio);
            if (precio == 0 && decimal.TryParse(Get(4), NumberStyles.Any, Formato.Cl, out var precioCl))
                precio = precioCl;

            Repo.SavePrecio(new PrecioItem
            {
                Tipo = tipo,
                Codigo = Get(0),
                Nombre = Get(1),
                Categoria = Get(2),
                Unidad = string.IsNullOrWhiteSpace(Get(3)) ? "UN" : Get(3),
                Precio = precio,
                Notas = Get(5)
            });
            importados++;
        }
        return importados;
    }

    private static List<string> ParseCsv(string linea, char sep)
    {
        var list = new List<string>();
        var sb = new StringBuilder();
        var enComillas = false;
        for (int i = 0; i < linea.Length; i++)
        {
            var c = linea[i];
            if (enComillas)
            {
                if (c == '"')
                {
                    if (i + 1 < linea.Length && linea[i + 1] == '"') { sb.Append('"'); i++; }
                    else enComillas = false;
                }
                else sb.Append(c);
            }
            else if (c == '"') enComillas = true;
            else if (c == sep) { list.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        list.Add(sb.ToString());
        return list;
    }
}
