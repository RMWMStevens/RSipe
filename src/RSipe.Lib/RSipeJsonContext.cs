using System.Text.Json;
using System.Text.Json.Serialization;
using RSipe.Lib.Accounts;
using RSipe.Lib.AtHome;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Health;
using RSipe.Lib.Import;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Offers;
using RSipe.Lib.Photos;
using RSipe.Lib.Products;
using RSipe.Lib.Push;
using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;
using RSipe.Lib.Swaps;
using RSipe.Lib.Translation;
using RSipe.Lib.Week;

namespace RSipe.Lib;

/// <summary>
/// JSON code generated at build time for the types the server and the client exchange. It works
/// with trimming, and the client starts faster than with reflection. Enums are written as their
/// names, so a body stays readable and a renumbered enum can't change its meaning.
/// The context default is <see cref="JsonSourceGenerationMode.Metadata"/>, so the generated
/// fast-path code of a type stays out of the first download unless the type needs it. The types
/// the client writes often keep <see cref="JsonSourceGenerationMode.Default"/> (metadata plus the
/// fast path), because the metadata path writes them slower.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, UseStringEnumConverter = true, GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(HealthResponse))]
[JsonSerializable(typeof(double[]), GenerationMode = JsonSourceGenerationMode.Default)]
[JsonSerializable(typeof(RecipeSummary[]))]
[JsonSerializable(typeof(RecipeDetails), GenerationMode = JsonSourceGenerationMode.Default)]
[JsonSerializable(typeof(Cook[]))]
[JsonSerializable(typeof(RecipeSave), GenerationMode = JsonSourceGenerationMode.Default)]
[JsonSerializable(typeof(ContributedVariation))]
[JsonSerializable(typeof(ContributedVariationSave), GenerationMode = JsonSourceGenerationMode.Default)]
[JsonSerializable(typeof(MyVariation[]))]
[JsonSerializable(typeof(PersonalNote[]))]
[JsonSerializable(typeof(PersonalNoteSave), GenerationMode = JsonSourceGenerationMode.Default)]
[JsonSerializable(typeof(RecipeRatingsView))]
[JsonSerializable(typeof(RecipeRatingSave), GenerationMode = JsonSourceGenerationMode.Default)]
[JsonSerializable(typeof(CookedPerson[]))]
[JsonSerializable(typeof(CookedSave), GenerationMode = JsonSourceGenerationMode.Default)]
[JsonSerializable(typeof(CookedSaved))]
[JsonSerializable(typeof(TranslationCorrectionPage))]
[JsonSerializable(typeof(TranslationCorrectionSave), GenerationMode = JsonSourceGenerationMode.Default)]
[JsonSerializable(typeof(IngredientName[]))]
[JsonSerializable(typeof(LinkImportRequest))]
[JsonSerializable(typeof(LinkImportAnswer))]
[JsonSerializable(typeof(TextImportRequest))]
[JsonSerializable(typeof(AiImportAnswer))]
[JsonSerializable(typeof(ImportedRecipe))]
[JsonSerializable(typeof(ImportJobStarted))]
[JsonSerializable(typeof(ImportJobSummary[]))]
[JsonSerializable(typeof(GramsPerCup[]))]
[JsonSerializable(typeof(ValidationProblemBody))]
[JsonSerializable(typeof(CodeRequest))]
[JsonSerializable(typeof(CodeAccepted))]
[JsonSerializable(typeof(CodeMailAnswer))]
[JsonSerializable(typeof(VerifyRequest))]
[JsonSerializable(typeof(SignInFailure))]
[JsonSerializable(typeof(Me))]
[JsonSerializable(typeof(PeopleList))]
[JsonSerializable(typeof(InviteRequest))]
[JsonSerializable(typeof(InviteSummary))]
[JsonSerializable(typeof(JoinRequestRequest))]
[JsonSerializable(typeof(JoinRefusal))]
[JsonSerializable(typeof(ShareLinkInfo))]
[JsonSerializable(typeof(ShareLinkRequest))]
[JsonSerializable(typeof(PhotoInfo))]
[JsonSerializable(typeof(FoodRules))]
[JsonSerializable(typeof(FoodRulesSave))]
[JsonSerializable(typeof(GroupSummary))]
[JsonSerializable(typeof(GroupSummary[]))]
[JsonSerializable(typeof(GroupRequest))]
[JsonSerializable(typeof(AddMemberRequest))]
[JsonSerializable(typeof(GroupMemberName[]))]
[JsonSerializable(typeof(GroupInvitation[]))]
[JsonSerializable(typeof(GroupFoodRulePart))]
[JsonSerializable(typeof(CheckedFoodRules))]
[JsonSerializable(typeof(GroupFoodRulesSave))]
[JsonSerializable(typeof(DefaultGroup))]
[JsonSerializable(typeof(ProductDetails))]
[JsonSerializable(typeof(ProductTimeSave))]
[JsonSerializable(typeof(CatalogueSwap))]
[JsonSerializable(typeof(CatalogueSwap[]))]
[JsonSerializable(typeof(SwapSave))]
[JsonSerializable(typeof(SwapChange))]
[JsonSerializable(typeof(WeekMeal))]
[JsonSerializable(typeof(WeekMeal[]))]
[JsonSerializable(typeof(WeekMealRequest))]
[JsonSerializable(typeof(PushSubscriptionRequest))]
[JsonSerializable(typeof(PushKeyAnswer))]
[JsonSerializable(typeof(WeekShoppingDays))]
[JsonSerializable(typeof(AtHomeList))]
[JsonSerializable(typeof(AtHomeItem))]
[JsonSerializable(typeof(AtHomeAddRequest), GenerationMode = JsonSourceGenerationMode.Default)]
[JsonSerializable(typeof(AtHomeStepRequest), GenerationMode = JsonSourceGenerationMode.Default)]
[JsonSerializable(typeof(AtHomeUpdateRequest), GenerationMode = JsonSourceGenerationMode.Default)]
[JsonSerializable(typeof(AdminIngredient))]
[JsonSerializable(typeof(AdminIngredient[]))]
[JsonSerializable(typeof(IngredientAdminSave))]
[JsonSerializable(typeof(IngredientUsage))]
[JsonSerializable(typeof(NevoFoodInfo[]))]
[JsonSerializable(typeof(IngredientNutrition))]
[JsonSerializable(typeof(RecipeRevisionList))]
[JsonSerializable(typeof(RecipeRevisionDetails))]
[JsonSerializable(typeof(RecipeRestore))]
[JsonSerializable(typeof(OffersPageResponse))]
[JsonSerializable(typeof(StorePick), GenerationMode = JsonSourceGenerationMode.Default)]
[JsonSerializable(typeof(RecipeOffersResponse))]
[JsonSerializable(typeof(WeekOfferLineResponse))]
public sealed partial class RSipeJsonContext : JsonSerializerContext;
