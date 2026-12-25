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
using RSipe.Lib.Shopping;
using RSipe.Lib.Statistics;
using RSipe.Lib.Swaps;
using RSipe.Lib.Translation;
using RSipe.Lib.Week;

namespace RSipe.Lib;

/// <summary>
/// JSON code generated at build time for the types the server and the client exchange. It works
/// with trimming, and the client starts faster than with reflection. Enums are written as their
/// names, so a body stays readable and a renumbered enum can't change its meaning.
/// No type sets a <see cref="JsonSourceGenerationMode"/> other than
/// <see cref="JsonSourceGenerationMode.Metadata"/> (Default and Serialization add the fast write
/// path): its generated code makes the first download larger; the metadata path writes slower
/// (docs/features/download-size.md). RSipeJsonContextTests fails when the default or a type sets another mode.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, UseStringEnumConverter = true, GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(HealthResponse))]
[JsonSerializable(typeof(double[]))]
[JsonSerializable(typeof(RecipeSummary[]))]
[JsonSerializable(typeof(SearchCorrection[]))]
[JsonSerializable(typeof(RecipeDetails))]
[JsonSerializable(typeof(Cook[]))]
[JsonSerializable(typeof(RecipeSave))]
[JsonSerializable(typeof(ContributedVariation))]
[JsonSerializable(typeof(ContributedVariationSave))]
[JsonSerializable(typeof(MyVariation[]))]
[JsonSerializable(typeof(PersonalNote[]))]
[JsonSerializable(typeof(PersonalNoteSave))]
[JsonSerializable(typeof(RecipeRatingsView))]
[JsonSerializable(typeof(RecipeRatingSave))]
[JsonSerializable(typeof(CookedPerson[]))]
[JsonSerializable(typeof(CookedSave))]
[JsonSerializable(typeof(CookedSaved))]
[JsonSerializable(typeof(CookedAtHome))]
[JsonSerializable(typeof(TranslationCorrectionPage))]
[JsonSerializable(typeof(TranslationCorrectionSave))]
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
[JsonSerializable(typeof(DayEntry))]
[JsonSerializable(typeof(DayEntry[]))]
[JsonSerializable(typeof(DayEntryRequest), GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(DayEntryChange), GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(ReadyItem[]))]
[JsonSerializable(typeof(PushSubscriptionRequest))]
[JsonSerializable(typeof(PushKeyAnswer))]
[JsonSerializable(typeof(WeekShoppingDays))]
[JsonSerializable(typeof(Dictionary<int, ShoppingGuests>))]
[JsonSerializable(typeof(AtHomeList))]
[JsonSerializable(typeof(AtHomeItem))]
[JsonSerializable(typeof(AtHomeAddRequest))]
[JsonSerializable(typeof(AtHomeStepRequest))]
[JsonSerializable(typeof(AtHomeUpdateRequest))]
[JsonSerializable(typeof(AtHomeRecipes))]
[JsonSerializable(typeof(AtHomePlanned[]))]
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
[JsonSerializable(typeof(StorePick))]
[JsonSerializable(typeof(RecipeOffersResponse))]
[JsonSerializable(typeof(WeekOfferLineResponse))]
[JsonSerializable(typeof(CookingStatistics))]
[JsonSerializable(typeof(OffersListRequest))]
public sealed partial class RSipeJsonContext : JsonSerializerContext;
