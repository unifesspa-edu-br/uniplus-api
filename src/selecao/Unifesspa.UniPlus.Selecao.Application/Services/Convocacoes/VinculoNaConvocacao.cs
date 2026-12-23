namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Enums;
using Domain.ValueObjects;

using DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

/// <summary>O vínculo ativo de graduação da pessoa diante do que a convocação pede.</summary>
/// <param name="SeAplica">Se algum documento depende do vínculo.</param>
/// <param name="Verificado">A resposta guardada; nula enquanto o sistema acadêmico não respondeu.</param>
public sealed record VinculoNaConvocacao(bool SeAplica, VinculoVerificado? Verificado)
{
    /// <summary>Nenhum documento depende do vínculo.</summary>
    public static VinculoNaConvocacao SemAplicacao { get; } = new(SeAplica: false, Verificado: null);

    public SituacaoDoVinculoAtivo Situacao => (SeAplica, Verificado) switch
    {
        (false, _) => SituacaoDoVinculoAtivo.NaoSeAplica,
        (true, null) => SituacaoDoVinculoAtivo.Pendente,
        (true, { PossuiVinculo: true }) => SituacaoDoVinculoAtivo.ComVinculo,
        _ => SituacaoDoVinculoAtivo.SemVinculo,
    };

    /// <param name="prazoAberto">Se a pessoa ainda pode enviar o que depende do vínculo.</param>
    public ConsultaDeVinculoDto ParaResposta(bool prazoAberto) => new(
        CodigoComRotulo<SituacaoDoVinculoAtivo>.De(Situacao), SeAplica ? Verificado?.ConsultadaEm : null,
        prazoAberto && Situacao == SituacaoDoVinculoAtivo.Pendente);
}
