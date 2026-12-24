namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A habilitação por chamada com uma etapa de heteroidentificação e duas bancas que atendem todas as modalidades: cada convocado vai a
/// uma delas. O formulário não pede documento nem resposta de quem foi convocado na ampla concorrência.
/// </summary>
internal static class ProcessoComBancasNaHabilitacaoDeTeste
{
    private const string PrefixoDaBanca = "banca_";

    internal static ProcessoSeletivo Montar(string nome, int quantasBancas = 2)
    {
        ProcessoSeletivo processo = ProcessoComHabilitacaoDeTeste.Novo(nome);
        Guid fase = ProcessoComHabilitacaoDeTeste.AcrescentarHabilitacao(processo, ordem: 2, agrupaEtapas: true);
        ProcessoComHabilitacaoDeTeste.DefinirFormularioDaHabilitacao(processo, fase);
        EtapaProcesso etapa = Heteroidentificacao(quantasBancas);
        PublicoDasEtapasDeTeste.Declarar(processo, etapa, ProcessoComHabilitacaoDeTeste.DadoDaModalidadeDaConvocacao);
        Result definidas = processo.DefinirEtapas([.. processo.Etapas, etapa], new([]));
        definidas.IsSuccess.Should().BeTrue(definidas.Error?.Message);
        return processo;
    }

    /// <summary>As bancas da etapa, na ordem em que o edital as declara.</summary>
    internal static Guid[] Bancas(ProcessoSeletivo processo) =>
        [.. processo.Etapas.SelectMany(static etapa => etapa.Bancas)
            .Where(static banca => banca.Chave.Valor.StartsWith(PrefixoDaBanca, StringComparison.Ordinal))
            .OrderBy(static banca => banca.Chave.Valor, StringComparer.Ordinal).Select(static banca => banca.Id)];

    /// <summary>Inclui na etapa mais uma banca de heteroidentificação, depois das que o processo já tem, e a devolve.</summary>
    internal static BancaDaEtapa IncluirBanca(ProcessoSeletivo processo)
    {
        Guid[] atuais = Bancas(processo);
        EtapaProcesso etapa = processo.Etapas.Single(candidata => candidata.Bancas.Any(banca => banca.Id == atuais[0]));
        BancaDaEtapa incluida = Banca(atuais.Length);
        etapa.DefinirBancas([.. etapa.Bancas, incluida]);
        return incluida;
    }

    private static EtapaProcesso Heteroidentificacao(int quantasBancas)
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "AVALIACAO_DE_TESTE", "Avaliação de teste", admitePontuacao: false,
            admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!;
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar("heteroidentificacao").Value!,
            new IdentificacaoDaEtapa("Heteroidentificação", CaraterEtapa.Eliminatoria, tipo, 2, FormulariosDoProcessoDeTeste.Habilitacao),
            new DeclaracaoDaAvaliacaoDaEtapa(null, null, null, null, null, null, null)).Value!;
        etapa.DefinirBancas([.. Enumerable.Range(0, quantasBancas).Select(Banca)]);
        return etapa;
    }

    // Um titular, na presidência, basta para a banca ficar pronta.
    private static BancaDaEtapa Banca(int posicao) => BancaDaEtapa.Criar(
        ChaveLocal.Criar($"{PrefixoDaBanca}{(char)('a' + posicao)}").Value!,
        TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Heteroidentificacao),
        RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
            ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!);
}
