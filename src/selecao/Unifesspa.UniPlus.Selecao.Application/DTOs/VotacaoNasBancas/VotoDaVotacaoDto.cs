namespace Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que quem consulta já fez e ainda pode fazer na votação.</summary>
public sealed record MinhaParticipacaoDto
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MeuVotoDto? MeuVoto { get; init; }

    public required bool PodeVotar { get; init; }

    public required IReadOnlyList<ImpedimentoDoAtoDto> ImpedimentosDoVoto { get; init; }

    /// <summary>Se a pessoa conduz o trabalho da banca; quem não conduz não encerra nem registra parecer.</summary>
    public required bool Conduz { get; init; }

    public required bool PodeEncerrar { get; init; }

    public required IReadOnlyList<ImpedimentoDoAtoDto> ImpedimentosDoEncerramento { get; init; }

    public required bool PodeRegistrarParecer { get; init; }

    public required IReadOnlyList<ImpedimentoDoAtoDto> ImpedimentosDoParecer { get; init; }

    public override string ToString() => nameof(MinhaParticipacaoDto);
}

/// <summary>O voto de quem consulta.</summary>
public sealed record MeuVotoDto(
    CodigoComRotulo<SentidoDoMotivo> Sentido,
    IReadOnlyList<MarcacaoDoParecerDto> Marcacoes,
    string Observacao)
{
    public override string ToString() => nameof(MeuVotoDto);
}
