namespace PIM.Domain;
public sealed class PackagingMeasurement
{
 public Guid Id{get;set;}=Guid.NewGuid();public Guid ProductId{get;set;}public string Context{get;set;}="SalePack";public int Version{get;set;}=1;public int ProductVersion{get;set;}public decimal NetWeightKg{get;set;}public decimal GrossWeightKg{get;set;}public decimal LengthCm{get;set;}public decimal WidthCm{get;set;}public decimal HeightCm{get;set;}public decimal BaseUnitsPerPack{get;set;}=1;public int? Tie{get;set;}public int? Hi{get;set;}public string SourceReference{get;set;}="";public DateTimeOffset MeasuredAt{get;set;}public string MeasuredBy{get;set;}="";public string Reason{get;set;}="";public string OriginalInputJson{get;set;}="{}";public DateTimeOffset CreatedAt{get;set;}=DateTimeOffset.UtcNow;
}
