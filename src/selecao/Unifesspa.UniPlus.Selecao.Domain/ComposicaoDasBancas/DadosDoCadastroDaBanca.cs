namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>O que a unidade informa de uma banca, ainda sem conferir.</summary>
/// <param name="Nome">O nome da banca.</param>
/// <param name="Local">O lugar em que a banca trabalha, quando informado.</param>
/// <param name="PeriodosDeTrabalho">Todos os períodos em que a banca trabalha; ausente vale como nenhum.</param>
public sealed record DadosDoCadastroDaBanca(string? Nome, string? Local, IReadOnlyList<PeriodoDeTrabalhoInformado?>? PeriodosDeTrabalho)
{
    /// <summary>Se a fase é organizada em chamadas: nela, cada período diz de que chamada é; nas outras, nenhum diz.</summary>
    public bool FaseOrganizadaEmChamadas { get; init; } = true;

    /// <summary>Quem já atua na banca e em outras, para conferir os horários; nulo quando ninguém atua nas duas.</summary>
    internal IntegrantesDaBanca? Integrantes { get; init; }

    /// <summary>O período do cronograma que limita os períodos de trabalho; nulo quando nada os limita.</summary>
    internal LimiteDosPeriodosDeTrabalho? Limite { get; init; }

    /// <summary>Os dados com o que a análise da banca exige dos períodos de trabalho.</summary>
    /// <param name="analise">A análise que a banca faz.</param>
    /// <param name="fuso">O fuso em que as recusas mostram os limites do cronograma.</param>
    internal DadosDoCadastroDaBanca NaAnalise(AnaliseComBancas analise, TimeZoneInfo fuso) => this with
    {
        FaseOrganizadaEmChamadas = analise.FaseOrganizadaEmChamadas,
        Limite = new(analise.PeriodoDoCronograma, fuso),
    };
}

/// <summary>Um período de trabalho informado pela unidade, ainda sem conferir.</summary>
/// <param name="NumeroDaChamada">A chamada em que a banca trabalha no período; nulo em fase sem chamadas.</param>
/// <param name="IniciaEm">O início do período.</param>
/// <param name="TerminaEm">O término do período, que não entra nele.</param>
public sealed record PeriodoDeTrabalhoInformado(int? NumeroDaChamada, DateTimeOffset? IniciaEm, DateTimeOffset? TerminaEm);
