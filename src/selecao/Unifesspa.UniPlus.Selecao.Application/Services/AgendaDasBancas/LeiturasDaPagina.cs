namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>O que se lê, além das próprias sessões, para montar uma página da agenda.</summary>
internal sealed record LeiturasDaPagina
{
    /// <summary>O instante da consulta.</summary>
    public required DateTimeOffset Agora { get; init; }

    /// <summary>O primeiro dia em que a banca pode se reunir, por chamada.</summary>
    public required IReadOnlyDictionary<Guid, PrimeiroDiaPermitido> PrimeirosDias { get; init; }

    /// <summary>O nome, a presença e o impedimento de remarcar das pessoas, no que quem consulta pode ver.</summary>
    public required PessoasDaPagina Pessoas { get; init; }

    /// <summary>A tolerância de atraso que valia quando cada sessão foi marcada; nula quando a unidade não a tinha informado.</summary>
    public required IReadOnlyDictionary<SessaoMarcada, int?> Tolerancias { get; init; }

    /// <summary>Se a banca foi encerrada; ela não traz o que se pode fazer com as sessões.</summary>
    public required bool Encerrada { get; init; }

    /// <summary>Se o acesso foi dado pela condução da banca.</summary>
    public required bool PelaConducao { get; init; }

    /// <summary>Se a integração que cria as salas está ligada.</summary>
    public required bool IntegracaoLigada { get; init; }

    internal static SessaoMarcada Marcada(SessaoAgendada sessao) => new(sessao.BancaId, sessao.AgendadaEm);

    // A impressão padrão do registro não mostra os nomes nem as presenças.
    public override string ToString() => nameof(LeiturasDaPagina);
}
