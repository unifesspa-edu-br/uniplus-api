namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// As quantidades por situação de quem foi apurado e as opções dos filtros. As opções são o que o edital das chamadas com a análise
/// declara, com ou sem alguém, e por isso não mudam com o filtro. O que se repete entre versões fica como a chamada mais recente diz.
/// </summary>
internal static class ResumoDosConvocadosDaAnalise
{
    internal static ResumoDasConvocacoesDaAnaliseDto De(
        IReadOnlyList<AnaliseNaChamada> chamadas, IReadOnlyList<ConvocacaoNaAnalise> linhas)
    {
        AnaliseNaChamada[] recentes = [.. chamadas.OrderByDescending(static daFase => daFase.Chamada.Numero)];
        (AnaliseNaChamada DaFase, ConfiguracaoDistribuicaoVagas Oferta)[] ofertas = [.. recentes.SelectMany(Atendidas)];
        return new()
        {
            Total = linhas.Count,
            Situacoes = PorSituacao(linhas),
            Chamadas = [.. recentes.Reverse().Select(static daFase => new ChamadaDaConvocacaoDto(daFase.Chamada.ChamadaId, daFase.Chamada.Numero))],
            Bancas = Bancas(recentes),
            Modalidades = Modalidades(ofertas),
            Cursos = Nomes(ofertas.Select(static item => item.Oferta.OfertaCurso!.CursoNome)),
            CidadesDoLocalDeOferta = Nomes(ofertas.Select(static item => item.Oferta.OfertaCurso!.CidadeDoLocalDeOferta)),
            TiposDeDeficiencia = TiposDeDeficiencia(recentes),
        };
    }

    private static QuantidadeNaSituacaoDto[] PorSituacao(IReadOnlyList<ConvocacaoNaAnalise> linhas) =>
        [.. CatalogoDe<SituacaoNaAnalise>.Valores().Select(situacao => new QuantidadeNaSituacaoDto(
            CodigoComRotulo<SituacaoNaAnalise>.De(situacao), linhas.Count(linha => linha.Situacao == situacao)))];

    private static BancaDaConvocacaoDto[] Bancas(AnaliseNaChamada[] recentes) =>
        [.. recentes.SelectMany(static daFase => daFase.Analise.BancasNumeradas())
            .DistinctBy(static banca => banca.Id).OrderBy(static banca => banca.Numero)];

    // Só as ofertas que têm alguma modalidade que a análise atende.
    private static IEnumerable<(AnaliseNaChamada, ConfiguracaoDistribuicaoVagas)> Atendidas(AnaliseNaChamada daFase) =>
        daFase.Versao.Configuracao.Vagas.DistribuicaoVagas
            .Where(oferta => oferta.Modalidades.Any(modalidade => daFase.Analise.Atende(modalidade.Codigo)))
            .Select(oferta => (daFase, oferta));

    private static ModalidadeNaAnaliseDto[] Modalidades((AnaliseNaChamada DaFase, ConfiguracaoDistribuicaoVagas Oferta)[] ofertas) =>
        [.. ofertas.SelectMany(static item => item.Oferta.Modalidades.Where(modalidade => item.DaFase.Analise.Atende(modalidade.Codigo)))
            .DistinctBy(static modalidade => modalidade.Codigo, StringComparer.Ordinal)
            .Select(static modalidade => new ModalidadeNaAnaliseDto(modalidade.Codigo, modalidade.Nome))];

    private static string[] Nomes(IEnumerable<string> nomes) =>
        [.. nomes.Distinct(StringComparer.Ordinal).OrderBy(OrdemAlfabetica.Chave, StringComparer.Ordinal)];

    private static TipoDeDeficienciaNaAnaliseDto[]? TiposDeDeficiencia(AnaliseNaChamada[] recentes) =>
        !EhBiopsicossocial(recentes) ? null : [.. recentes.Select(static daFase => daFase.Versao)
            .DistinctBy(static versao => versao.NumeroDaVersao)
            .SelectMany(static versao => DadosDasPessoasNaAnalise.Nomear(Declarados(versao), DadosDasPessoasNaAnalise.Rotulos(versao)))
            .DistinctBy(static tipo => tipo.Codigo, StringComparer.Ordinal)];

    internal static bool EhBiopsicossocial(IReadOnlyList<AnaliseNaChamada> chamadas) =>
        chamadas.Any(static daFase => daFase.Analise.Analise.Tipo.Codigo == TipoDeBanca.AvaliacaoBiopsicossocial);

    // Só o que a pergunta do edital oferece.
    private static IEnumerable<string> Declarados(ConfiguracaoVigente versao)
    {
        IReadOnlyList<ValorDominioDeclaradoCongelado> declarados = versao.Lida.DadosDeCatalogo.ValoresSelecionaveisCongelados?
            .GetValueOrDefault(AtendimentoEspecializado.DadoTipoDeficiencia) ?? [];
        return declarados.OrderBy(static valor => valor.Ordem).Select(static valor => valor.Codigo);
    }
}
