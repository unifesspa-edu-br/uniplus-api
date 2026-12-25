namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A habilitação por chamada com uma etapa de heteroidentificação e duas bancas que atendem todas as modalidades: cada convocado vai a
/// uma delas. Quando pedido, as bancas da etapa são de avaliação biopsicossocial. O formulário não pede documento nem resposta de
/// quem foi convocado na ampla concorrência. A entrevista, quando pedida, é outra etapa da fase, com as bancas a cargo de outra
/// unidade.
/// </summary>
internal static class ProcessoComBancasNaHabilitacaoDeTeste
{
    private const string PrefixoDaBanca = "banca_";
    private const string PerguntaDoPublico = "CONCORRER_PCD";
    private const string BancaDaEntrevista = "entrevista_a";

    internal static ProcessoSeletivo Montar(
        string nome, int quantasBancas = 2, bool publicoPorResposta = false, bool entrevistaDeOutraUnidade = false,
        bool biopsicossocial = false)
    {
        ProcessoSeletivo processo = publicoPorResposta
            ? ProcessoComHabilitacaoDeTeste.Novo(nome, PerguntaObrigatoria()) : ProcessoComHabilitacaoDeTeste.Novo(nome);
        Guid fase = ProcessoComHabilitacaoDeTeste.AcrescentarHabilitacao(processo, ordem: 2, agrupaEtapas: true);
        ProcessoComHabilitacaoDeTeste.DefinirFormularioDaHabilitacao(processo, fase);
        EtapaProcesso etapa = Heteroidentificacao(quantasBancas);
        if (biopsicossocial) etapa.DefinirBancas([.. Enumerable.Range(0, quantasBancas).Select(BancaBiopsicossocial)]);
        if (publicoPorResposta) etapa.DefinirCondicaoDoPublico(QuemRespondeuSim());
        else PublicoDasEtapasDeTeste.Declarar(processo, etapa, ProcessoComHabilitacaoDeTeste.DadoDaModalidadeDaConvocacao);
        Result definidas = processo.DefinirEtapas([.. processo.Etapas, etapa], new([]));
        definidas.IsSuccess.Should().BeTrue(definidas.Error?.Message);
        if (entrevistaDeOutraUnidade) AcrescentarEntrevistaDoCeps(processo);
        return processo;
    }

    /// <summary>A banca da entrevista, que identifica a análise dela.</summary>
    internal static Guid Entrevista(ProcessoSeletivo processo) =>
        processo.Etapas.SelectMany(static etapa => etapa.Bancas).Single(static banca => banca.Chave.Valor == BancaDaEntrevista).Id;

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

    private static void AcrescentarEntrevistaDoCeps(ProcessoSeletivo processo)
    {
        EtapaProcesso entrevista = NovaEtapa("entrevista", "Entrevista", 3);
        entrevista.DefinirBancas([Banca(BancaDaEntrevista, TipoDeBanca.Entrevista)]);
        entrevista.DefinirUnidadeDasBancas(UnidadesDeTeste.Ceps);
        PublicoDasEtapasDeTeste.Declarar(processo, entrevista, ProcessoComHabilitacaoDeTeste.DadoDaModalidadeDaConvocacao);
        processo.DefinirEtapas([.. processo.Etapas, entrevista], new([])).IsSuccess.Should().BeTrue();
    }

    private static DadoColetado PerguntaObrigatoria() => DadoColetadoDeTeste.Coletando(PerguntaDoPublico, 1)
        .ComRotulo("Você quer concorrer às vagas para pessoa com deficiência?").ComObrigatoriedade(Obrigatoriedade.Sempre).Construir();

    private static PredicadoDnf QuemRespondeuSim() => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, CondicaoDnf.Criar(PerguntaDoPublico, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;

    private static EtapaProcesso Heteroidentificacao(int quantasBancas)
    {
        EtapaProcesso etapa = NovaEtapa("heteroidentificacao", "Heteroidentificação", 2);
        etapa.DefinirBancas([.. Enumerable.Range(0, quantasBancas).Select(Banca)]);
        return etapa;
    }

    private static EtapaProcesso NovaEtapa(string chave, string nome, int ordem)
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "AVALIACAO_DE_TESTE", "Avaliação de teste", admitePontuacao: false,
            admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!;
        return EtapaProcesso.Criar(ChaveLocal.Criar(chave).Value!,
            new IdentificacaoDaEtapa(nome, CaraterEtapa.Eliminatoria, tipo, ordem, FormulariosDoProcessoDeTeste.Habilitacao),
            new DeclaracaoDaAvaliacaoDaEtapa(null, null, null, null, null, null, null)).Value!;
    }

    private static BancaDaEtapa Banca(int posicao) =>
        Banca($"{PrefixoDaBanca}{(char)('a' + posicao)}", TipoDeBanca.Heteroidentificacao);

    private static BancaDaEtapa BancaBiopsicossocial(int posicao) =>
        Banca($"{PrefixoDaBanca}{(char)('a' + posicao)}", TipoDeBanca.AvaliacaoBiopsicossocial);

    // Um titular, na presidência, basta para a banca ficar pronta.
    private static BancaDaEtapa Banca(string chave, TipoDeBanca tipoDaBanca) => BancaDaEtapa.Criar(
        ChaveLocal.Criar(chave).Value!,
        TiposDeBancaCopiadosDeTeste.De(tipoDaBanca),
        RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
            ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!);
}
