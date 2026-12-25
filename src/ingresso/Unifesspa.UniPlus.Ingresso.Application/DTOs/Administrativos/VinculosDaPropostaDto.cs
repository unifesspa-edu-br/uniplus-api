namespace Unifesspa.UniPlus.Ingresso.Application.DTOs.Administrativos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>O vínculo ativo de graduação de quem um curso da proposta convocaria, consultado na hora e não guardado.</summary>
/// <param name="ResumoDaProposta">O resumo da lista inteira. Diferente do que a lista dos convocados trouxe, a lista mudou.</param>
/// <param name="Convocados">Os convocados do curso, pela ordem de classificação.</param>
public sealed record VinculosDaPropostaDto(string ResumoDaProposta, IReadOnlyList<VinculoDoConvocadoDto> Convocados)
{
    public override string ToString() => nameof(VinculosDaPropostaDto);
}

/// <summary>O que se sabe do vínculo de uma pessoa da proposta.</summary>
public sealed record VinculoDoConvocadoDto
{
    /// <summary>O número da inscrição.</summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "selecao.inscricoes.numero_inscricao")]
    public required string NumeroInscricao { get; init; }

    /// <summary>
    /// Se a pessoa tem vínculo. Ainda não verificado quando o sistema acadêmico não respondeu, e não se aplica quando nenhum
    /// documento da fase depende do vínculo.
    /// </summary>
    [ProtegidoComo(ClassificacaoDeProtecao.Pessoal)]
    public required CodigoComRotulo<SituacaoDoVinculoAtivo> VinculoAtivo { get; init; }

    public override string ToString() => nameof(VinculoDoConvocadoDto);
}
