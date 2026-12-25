using LangLab.Ai.Application.Features.Roleplay;
using LangLab.Ai.Application.Features.Roleplay.Turns;
using LangLab.Ai.Application.Features.Roleplay.Summary;
using LangLab.Ai.Contracts;

namespace LangLab.Ai.Infrastructure.Testing;

internal static class MockRoleplayResponses
{
    internal static RoleplayTurnOutput BuildTurn(string userPrompt, string learnerTurn, bool isUk)
    {
        var lower = learnerTurn.ToLowerInvariant();
        var completed = new List<string>();
        var isRestaurant = userPrompt.Contains("SCENARIO_ID=restaurant-madrid", StringComparison.OrdinalIgnoreCase);
        var isHotel = userPrompt.Contains("SCENARIO_ID=hotel-checkin", StringComparison.OrdinalIgnoreCase);
        var isCafe = userPrompt.Contains("SCENARIO_ID=cafe-smalltalk", StringComparison.OrdinalIgnoreCase);

        if (isRestaurant)
        {
            if (lower.Contains("hola") || lower.Contains("buenas") || lower.Contains("agua") || lower.Contains("café") || lower.Contains("vino") || lower.Contains("bebida"))
                completed.Add("greet");
            if (lower.Contains("paella") || lower.Contains("tapas") || lower.Contains("tortilla") || lower.Contains("quiero") || lower.Contains("quisiera") || lower.Contains("pedir") || lower.Contains("plato") || lower.Contains("comer"))
                completed.Add("order");
            if (lower.Contains("cuenta") || lower.Contains("pagar") || lower.Contains("tarjeta"))
                completed.Add("bill");
        }
        else if (isHotel)
        {
            if (lower.Contains("reserva") || lower.Contains("nombre") || lower.Contains("llamo") || lower.Contains("habitación"))
                completed.Add("confirm");
            if (lower.Contains("desayuno") || lower.Contains("hora") || lower.Contains("piscina"))
                completed.Add("breakfast");
            if (lower.Contains("wifi") || lower.Contains("wi-fi") || lower.Contains("contraseña") || lower.Contains("salida") || lower.Contains("check-out"))
                completed.Add("wifi");
        }
        else if (isCafe)
        {
            if (lower.Contains("llamo") || lower.Contains("soy de") || lower.Contains("hola"))
                completed.Add("intro");
            if (lower.Contains("gusta") || lower.Contains("tiempo libre") || lower.Contains("música") || lower.Contains("leer") || lower.Contains("viajar"))
                completed.Add("hobby");
            if (lower.Contains("?") || lower.Contains("y tú") || lower.Contains("qué te"))
                completed.Add("question");
        }
        else
        {
            if (lower.Contains("dolor") || lower.Contains("duele") || lower.Contains("tos") || lower.Contains("fiebre") || lower.Contains("días"))
                completed.Add("symptoms");
            if (lower.Contains("alerg") || lower.Contains("temperatura") || lower.Contains("no tengo"))
                completed.Add("allergies");
            if (lower.Contains("pastilla") || lower.Contains("medicamento") || lower.Contains("dosis") || lower.Contains("receta") || lower.Contains("cuántas"))
                completed.Add("prescription");
        }

        string reply;
        if (isRestaurant && completed.Contains("bill"))
        {
            reply = "¡Por supuesto! Aquí tiene la cuenta: son 24 euros. ¿Prefiere pagar con tarjeta o en efectivo? ¡Muchas gracias por su visita!";
        }
        else if (isRestaurant && completed.Contains("order"))
        {
            reply = "¡Excelente elección! Nuestra paella está deliciosa hoy. Se la traigo enseguida. ¿Desea algo más o le traigo la cuenta cuando termine?";
        }
        else if (isRestaurant)
        {
            reply = "¡Muy bien! Enseguida le traigo la bebida. ¿Ya sabe qué plato principal desea pedir?";
        }
        else if (isHotel)
        {
            reply = "¡Perfecto! Aquí tiene la llave de la habitación 304. El desayuno es de 7:30 a 10:30 y la clave del Wi-Fi es Sol2026. ¿Necesita algo más?";
        }
        else if (isCafe)
        {
            reply = "¡Qué interesante! A mí también me encanta conocer gente nueva y explorar la ciudad los fines de semana. ¿Qué te gusta hacer en tu tiempo libre?";
        }
        else
        {
            reply = "Entiendo perfectamente. Voy a recetarle un jarabe cada ocho horas durante cinco días y mucho descanso. ¿Tiene alguna alergia a medicamentos?";
        }

        var corrections = new List<TutorCorrectionDto>();
        if (lower.Contains("soy en"))
        {
            corrections.Add(new TutorCorrectionDto(
                "soy en",
                "estoy en",
                isUk ? "Для місця розташування вживаємо «estar»." : "Use 'estar' for physical location."));
        }

        return new RoleplayTurnOutput(
            Reply: reply,
            Explanation: isUk
                ? "Чудова репліка в межах сценарію! Продовжуйте діалог іспанською, щоб закрити всі місії."
                : "Great in-character turn! Keep the conversation flowing in Spanish to complete all missions.",
            Corrections: corrections,
            Tips: isUk
                ? ["Використовуйте «Quisiera...» або «¿Me podría traer...?» для ввічливого прохання."]
                : ["Use 'Quisiera...' or '¿Me podría traer...?' for polite requests."],
            CompletedMissionIds: completed,
            FollowUpPrompts: isRestaurant
                ? ["Quisiera una paella de verduras, por favor.", "¿Me podría traer la cuenta, por favor?"]
                : ["Muchas gracias, todo está muy claro.", "¿A qué hora empieza mañana?"]);
    }

    internal static RoleplayFinishAgentOutput BuildSummary(string userPrompt, string transcript, bool isUk)
    {
        var hasMultipleMissions = userPrompt.Contains("bill", StringComparison.OrdinalIgnoreCase)
            || userPrompt.Contains("wifi", StringComparison.OrdinalIgnoreCase)
            || userPrompt.Contains("question", StringComparison.OrdinalIgnoreCase)
            || userPrompt.Contains("prescription", StringComparison.OrdinalIgnoreCase);

        var score = hasMultipleMissions ? 92 : 78;
        return new RoleplayFinishAgentOutput(
            OverallScore: score,
            GoalAchieved: hasMultipleMissions,
            StrongPhrases:
            [
                "Quisiera pedir el plato del día, por favor.",
                "¿Me podría traer la cuenta, por favor?"
            ],
            ImprovementTips: isUk
                ? [
                    "Додавайте ввічливі формули на початку прохання («Disculpe», «Por favor»).",
                    "Використовуйте повні речення для уточнення деталей замовлення."
                  ]
                : [
                    "Add polite openers like 'Disculpe' and 'Por favor' to sound more natural.",
                    "Use complete sentences when clarifying details."
                  ],
            NextStepHint: isUk
                ? "Спробуйте сценарій рівня A2 («Заселення в готель»), щоб закріпити запитання про час та умови."
                : "Try the A2 Hotel Check-in scenario next to practice asking practical travel questions.");
    }
}
