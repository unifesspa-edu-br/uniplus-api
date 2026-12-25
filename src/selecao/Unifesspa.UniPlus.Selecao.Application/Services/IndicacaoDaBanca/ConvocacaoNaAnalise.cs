namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;

/// <summary>Uma pessoa convocada numa chamada cuja versão do edital tem a análise.</summary>
internal sealed record ConvocadoDaChamada(ConvocacaoView Convocacao, AnaliseNaChamada DaChamada)
{
    internal string Modalidade => Convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo;

    /// <summary>A oferta de curso da convocação, como a versão da chamada a copiou.</summary>
    internal CopiaDaOfertaDeCurso Oferta => DaChamada.Versao.Configuracao.Vagas.DistribuicaoVagas
        .First(distribuicao => distribuicao.OfertaCursoOrigemId == Convocacao.GrupoDeVagasDeOrigem.OfertaCursoId).OfertaCurso!;

    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(ConvocadoDaChamada);
}

/// <summary>Onde a pessoa convocada está na análise; a banca só vem de quem já tem.</summary>
internal sealed record ConvocacaoNaAnalise(ConvocadoDaChamada Convocado, SituacaoNaAnalise Situacao, Guid? BancaId) : ILinhaIdentificada
{
    public Guid IdDaLinha => Convocado.Convocacao.Id;

    internal ConvocacaoNaVersao NaVersao => new(Convocado.Convocacao, Convocado.DaChamada.Versao);

    /// <summary>A banca da pessoa, com a posição dela entre as da análise; nula quando não tem.</summary>
    internal BancaDaConvocacaoDto? Banca() => BancaId is { } daPessoa
        ? Convocado.DaChamada.Analise.BancasNumeradas().Single(banca => banca.Id == daPessoa)
        : null;

    // Dado protegido: não sai na impressão padrão.
    public override string ToString() => nameof(ConvocacaoNaAnalise);
}
