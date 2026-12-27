namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Se a banca que declara o impedimento de quem avaliou pode julgar um recurso.</summary>
internal enum ImpedimentoDaBanca
{
    /// <summary>A banca não declara o impedimento, ou ninguém que atua nela avaliou a pessoa.</summary>
    Nenhum,

    /// <summary>A banca declara o impedimento e não se sabe quem avaliou: nenhum ato é aceito.</summary>
    SemSaberQuemAvaliou,

    /// <summary>Alguém que atua na banca avaliou a pessoa: para a banca, o julgamento não se mostra.</summary>
    Impedida,
}

internal static class ConferenciaDoImpedimentoDaBanca
{
    internal static ImpedimentoDaBanca Calcular(QuemAvaliou quem, LugaresDaBanca lugares) => quem switch
    {
        _ when quem.IntegraABanca(lugares) => ImpedimentoDaBanca.Impedida,
        { EhConhecido: false } => ImpedimentoDaBanca.SemSaberQuemAvaliou,
        _ => ImpedimentoDaBanca.Nenhum,
    };
}
