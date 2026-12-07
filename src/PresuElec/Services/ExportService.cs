using System.Globalization;
using System.IO;
using System.Text;
using ClosedXML.Excel;
using PresuElec.Data;
using PresuElec.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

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

    public static void ExportPdf(Proyecto p, string clienteNombre, string path)
    {
        var totalTexto = Formato.Moneda(p.Total);

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.4f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(9).FontFamily("Lato").FontColor(Colors.Grey.Darken4));

                page.Header().Element(c => Cabecera(c, p));
                page.Content().PaddingVertical(10).Element(c => Contenido(c, p, clienteNombre));
                page.Footer().Element(c => Pie(c, totalTexto));
            });
        }).GeneratePdf(path);
    }

    private static void Cabecera(IContainer c, Proyecto p)
    {
        c.Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                var logo = Empresa.Logo;
                if (!string.IsNullOrWhiteSpace(logo) && File.Exists(logo))
                    col.Item().Height(45).Image(logo).FitHeight();
                col.Item().Text(Empresa.Nombre).FontSize(15).Bold().FontColor(Colors.Blue.Darken3);
                var lineas = new List<string>();
                if (!string.IsNullOrWhiteSpace(Empresa.Giro)) lineas.Add("Giro: " + Empresa.Giro);
                if (!string.IsNullOrWhiteSpace(Empresa.Direccion)) lineas.Add(Empresa.Direccion + (string.IsNullOrWhiteSpace(Empresa.Comuna) ? "" : ", " + Empresa.Comuna));
                if (!string.IsNullOrWhiteSpace(Empresa.Telefono)) lineas.Add("Contacto: " + Empresa.Telefono);
                if (!string.IsNullOrWhiteSpace(Empresa.Email)) lineas.Add("Email: " + Empresa.Email);
                if (!string.IsNullOrWhiteSpace(Empresa.Web)) lineas.Add("Web: " + Empresa.Web);
                foreach (var l in lineas)
                    col.Item().Text(l).FontSize(8).FontColor(Colors.Grey.Darken1);
            });

            row.ConstantItem(190).Column(col =>
            {
                col.Item().AlignRight().Text("PRESUPUESTO").FontSize(16).Bold().FontColor(Colors.Blue.Darken3);
                col.Item().AlignRight().Text($"N° {p.Id:0000}").FontSize(10).SemiBold();
                col.Item().AlignRight().Text($"Fecha: {p.Fecha}").FontSize(8);
                col.Item().AlignRight().Text($"Validez: {Empresa.ValidezDias} días").FontSize(8);
                col.Item().AlignRight().Text($"Estado: {p.Estado}").FontSize(8);
            });
        });
    }

    private static void Contenido(IContainer c, Proyecto p, string clienteNombre)
    {
        c.Column(col =>
        {
            col.Spacing(8);

            col.Item().Background(Colors.Grey.Lighten4).Padding(8).Row(row =>
            {
                row.RelativeItem().Column(x =>
                {
                    x.Item().Text("CLIENTE").FontSize(7).Bold().FontColor(Colors.Grey.Darken1);
                    x.Item().Text(string.IsNullOrWhiteSpace(clienteNombre) ? "—" : clienteNombre).FontSize(10).SemiBold();
                });
                row.RelativeItem().Column(x =>
                {
                    x.Item().Text("PROYECTO").FontSize(7).Bold().FontColor(Colors.Grey.Darken1);
                    x.Item().Text(string.IsNullOrWhiteSpace(p.Nombre) ? "—" : p.Nombre).FontSize(10).SemiBold();
                });
                row.RelativeItem().Column(x =>
                {
                    x.Item().Text("UBICACIÓN").FontSize(7).Bold().FontColor(Colors.Grey.Darken1);
                    var ubi = string.Join(", ", new[] { p.Direccion, p.Comuna }.Where(s => !string.IsNullOrWhiteSpace(s)));
                    x.Item().Text(string.IsNullOrWhiteSpace(ubi) ? "—" : ubi).FontSize(9);
                });
            });

            col.Item().Table(table =>
            {
                table.ColumnsDefinition(cols =>
                {
                    cols.ConstantColumn(22);
                    cols.ConstantColumn(52);
                    cols.RelativeColumn();
                    cols.ConstantColumn(34);
                    cols.ConstantColumn(42);
                    cols.ConstantColumn(62);
                    cols.ConstantColumn(68);
                });

                table.Header(h =>
                {
                    h.Cell().Element(Head).Text("#").FontSize(8).Bold().FontColor(Colors.White);
                    h.Cell().Element(Head).Text("Código").FontSize(8).Bold().FontColor(Colors.White);
                    h.Cell().Element(Head).Text("Descripción").FontSize(8).Bold().FontColor(Colors.White);
                    h.Cell().Element(Head).AlignRight().Text("Un.").FontSize(8).Bold().FontColor(Colors.White);
                    h.Cell().Element(Head).AlignRight().Text("Cant.").FontSize(8).Bold().FontColor(Colors.White);
                    h.Cell().Element(Head).AlignRight().Text("P. Unit.").FontSize(8).Bold().FontColor(Colors.White);
                    h.Cell().Element(Head).AlignRight().Text("Total").FontSize(8).Bold().FontColor(Colors.White);
                });

                var n = 1;
                foreach (var i in p.Items)
                {
                    table.Cell().Element(Body).Text(n.ToString());
                    table.Cell().Element(Body).Text(i.Codigo);
                    table.Cell().Element(Body).Text(i.Descripcion);
                    table.Cell().Element(Body).AlignRight().Text(i.Unidad);
                    table.Cell().Element(Body).AlignRight().Text(Formato.Cantidad(i.Cantidad));
                    table.Cell().Element(Body).AlignRight().Text(Formato.Moneda(i.PrecioUnitario));
                    table.Cell().Element(Body).AlignRight().Text(Formato.Moneda(i.Subtotal));
                    n++;
                }
            });

            col.Item().AlignRight().Width(250).Column(t =>
            {
                TotalFila(t, "Costo directo", Formato.Moneda(p.CostoDirecto));
                if (p.PctGg != 0) TotalFila(t, $"Gastos generales ({p.PctGg:N1}%)", Formato.Moneda(p.GastosGenerales));
                if (p.PctUtilidad != 0) TotalFila(t, $"Utilidad ({p.PctUtilidad:N1}%)", Formato.Moneda(p.Utilidad));
                TotalFila(t, "Subtotal", Formato.Moneda(p.Subtotal), true);
                TotalFila(t, $"IVA ({p.PctIva:N0}%)", Formato.Moneda(p.Iva));
                t.Item().BorderTop(1).BorderColor(Colors.Blue.Darken3).PaddingTop(3).Row(r =>
                {
                    r.RelativeItem().Text("TOTAL").FontSize(11).Bold().FontColor(Colors.Blue.Darken3);
                    r.ConstantItem(110).AlignRight().Text(Formato.Moneda(p.Total)).FontSize(11).Bold().FontColor(Colors.Blue.Darken3);
                });
            });

            if (!string.IsNullOrWhiteSpace(p.Notas))
            {
                col.Item().PaddingTop(4).Column(x =>
                {
                    x.Item().Text("Observaciones").FontSize(8).Bold().FontColor(Colors.Grey.Darken2);
                    x.Item().Text(p.Notas).FontSize(8);
                });
            }

            col.Item().PaddingTop(18).Row(row =>
            {
                row.RelativeItem().Column(x =>
                {
                    x.Item().PaddingTop(24).Column(sig =>
                    {
                        sig.Item().LineHorizontal(0.7f).LineColor(Colors.Grey.Darken2);
                        sig.Item().PaddingTop(4).AlignCenter().Text("Elaborado por").FontSize(7).FontColor(Colors.Grey.Darken1);
                        if (!string.IsNullOrWhiteSpace(p.ElaboradoPor))
                            sig.Item().AlignCenter().Text(p.ElaboradoPor).FontSize(9).SemiBold();
                    });
                });
                row.ConstantItem(40);
                row.RelativeItem().Column(x =>
                {
                    x.Item().PaddingTop(24).Column(sig =>
                    {
                        sig.Item().LineHorizontal(0.7f).LineColor(Colors.Grey.Darken2);
                        sig.Item().PaddingTop(4).AlignCenter().Text("Aprobado por cliente").FontSize(7).FontColor(Colors.Grey.Darken1);
                    });
                });
            });
        });
    }

    private static void TotalFila(ColumnDescriptor t, string etiqueta, string valor, bool destacar = false)
    {
        t.Item().Row(r =>
        {
            var color = destacar ? Colors.Grey.Darken3 : Colors.Grey.Darken1;
            if (destacar)
            {
                r.RelativeItem().Text(etiqueta).FontSize(8).FontColor(color).Bold();
                r.ConstantItem(110).AlignRight().Text(valor).FontSize(8).Bold();
            }
            else
            {
                r.RelativeItem().Text(etiqueta).FontSize(8).FontColor(color);
                r.ConstantItem(110).AlignRight().Text(valor).FontSize(8);
            }
        });
    }

    private static void Pie(IContainer c, string totalTexto)
    {
        c.Row(row =>
        {
            row.RelativeItem().Text("Presupuesto generado con VM Electric · Valores en pesos chilenos (CLP)")
                .FontSize(7).FontColor(Colors.Grey.Darken1);
            row.ConstantItem(90).AlignRight().Text(x =>
            {
                x.Span("Página ").FontSize(7).FontColor(Colors.Grey.Darken1);
                x.CurrentPageNumber().FontSize(7).FontColor(Colors.Grey.Darken1);
                x.Span(" de ").FontSize(7).FontColor(Colors.Grey.Darken1);
                x.TotalPages().FontSize(7).FontColor(Colors.Grey.Darken1);
            });
        });
    }

    private static IContainer Head(IContainer c) =>
        c.Background(Colors.Blue.Darken3).PaddingVertical(4).PaddingHorizontal(3);

    private static IContainer Body(IContainer c) =>
        c.BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingVertical(3).PaddingHorizontal(3);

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
        ws.Cell("A1").Style.Font.FontColor = XLColor.FromHtml("#0B3A66");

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
        ws.Cell("A4").Style.Font.FontSize = 14;
        ws.Cell("A4").Style.Font.FontColor = XLColor.FromHtml("#0B3A66");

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
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B3A66");
            cell.Style.Alignment.Horizontal = i >= 4 ? XLAlignmentHorizontalValues.Right : XLAlignmentHorizontalValues.Left;
            cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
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
        ws.Range(fila, 6, fila, 7).Style.Fill.BackgroundColor = XLColor.FromHtml("#E8F0FA");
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
