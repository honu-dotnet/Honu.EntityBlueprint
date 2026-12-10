using System.Text.Json.Serialization;

namespace Shop.Client.Dto;

// Hand-written part: lets System.Text.Json read and write the derived payment types.
[JsonPolymorphic(TypeDiscriminatorPropertyName = "@odata.type")]
[JsonDerivedType(typeof(CardPayment), "#Shop.CardPayment")]
[JsonDerivedType(typeof(BankTransfer), "#Shop.BankTransfer")]
public abstract partial class Payment;
