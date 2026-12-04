using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Drawing.Wordprocessing;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using StepInDev.Quiz.Domain.Quizzes;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace StepInDev.Quiz.Application.Quizzes;

public static partial class QuizDocxWriter
{
    private static void AppendImage(
        MainDocumentPart main,
        Body body,
        QuizDocxImage image,
        int imageIndex)
    {
        ArgumentNullException.ThrowIfNull(main);
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(image);

        var partType = image.ContentType switch
        {
            QuizImage.PngContentType => ImagePartType.Png,
            QuizImage.JpegContentType => ImagePartType.Jpeg,
            _ => throw new InvalidQuizException("Поддерживаются только изображения PNG и JPEG.")
        };

        var imagePart = main.AddImagePart(partType);
        using (var dataStream = new MemoryStream(image.Data))
        {
            imagePart.FeedData(dataStream);
        }

        var relationshipId = main.GetIdOfPart(imagePart);
        var (widthEmu, heightEmu) = ScaleToMaxWidth(image.Width, image.Height);

        var picture = new PIC.Picture();
        var nvPic = new PIC.NonVisualPictureProperties();
        nvPic.AppendChild(new PIC.NonVisualDrawingProperties
        {
            Id = (UInt32Value)0U,
            Name = $"image{imageIndex}"
        });
        nvPic.AppendChild(new PIC.NonVisualPictureDrawingProperties());
        picture.AppendChild(nvPic);

        var blipFill = new PIC.BlipFill();
        blipFill.AppendChild(new A.Blip
        {
            Embed = relationshipId,
            CompressionState = A.BlipCompressionValues.Print
        });
        var stretch = new A.Stretch();
        stretch.AppendChild(new A.FillRectangle());
        blipFill.AppendChild(stretch);
        picture.AppendChild(blipFill);

        var shapeProps = new PIC.ShapeProperties();
        var transform = new A.Transform2D();
        transform.AppendChild(new A.Offset { X = 0L, Y = 0L });
        transform.AppendChild(new A.Extents { Cx = widthEmu, Cy = heightEmu });
        shapeProps.AppendChild(transform);
        var geometry = new A.PresetGeometry { Preset = A.ShapeTypeValues.Rectangle };
        geometry.AppendChild(new A.AdjustValueList());
        shapeProps.AppendChild(geometry);
        picture.AppendChild(shapeProps);

#pragma warning disable S1075 // DrawingML schema URI required by the Open XML picture part.
        var graphicData = new A.GraphicData
        {
            Uri = DrawingMlPictureNamespace
        };
#pragma warning restore S1075
        graphicData.AppendChild(picture);
        var graphic = new A.Graphic();
        graphic.AppendChild(graphicData);

        var inline = new DW.Inline();
        inline.AppendChild(new DW.Extent { Cx = widthEmu, Cy = heightEmu });
        inline.AppendChild(new DW.EffectExtent
        {
            LeftEdge = 0L,
            TopEdge = 0L,
            RightEdge = 0L,
            BottomEdge = 0L
        });
        inline.AppendChild(new DW.DocProperties
        {
            Id = (UInt32Value)(uint)(imageIndex + 1),
            Name = $"Picture {imageIndex + 1}"
        });
        var nvGraphic = new DW.NonVisualGraphicFrameDrawingProperties();
        nvGraphic.AppendChild(new A.GraphicFrameLocks { NoChangeAspect = true });
        inline.AppendChild(nvGraphic);
        inline.AppendChild(graphic);

        var drawing = new Drawing();
        drawing.AppendChild(inline);
        var run = new Run();
        run.AppendChild(drawing);
        var paragraph = new Paragraph();
        paragraph.AppendChild(run);
        body.AppendChild(paragraph);
    }

    private static (long WidthEmu, long HeightEmu) ScaleToMaxWidth(int widthPx, int heightPx)
    {
        var widthEmu = widthPx * EmuPerInch / AssumedDpi;
        var heightEmu = heightPx * EmuPerInch / AssumedDpi;
        if (widthEmu > MaxImageWidthEmu && widthEmu > 0)
        {
            heightEmu = heightEmu * MaxImageWidthEmu / widthEmu;
            widthEmu = MaxImageWidthEmu;
        }

        return (widthEmu, heightEmu);
    }

}
