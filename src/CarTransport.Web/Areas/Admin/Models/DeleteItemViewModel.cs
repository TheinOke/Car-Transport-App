namespace CarTransport.Web.Areas.Admin.Models;

public sealed record DeleteItemViewModel(int Id, string ItemName, string ItemType, string DeleteAction);
