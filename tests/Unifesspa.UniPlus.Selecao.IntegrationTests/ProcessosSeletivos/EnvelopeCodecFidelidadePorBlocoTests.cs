namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EnvelopeCodecFidelidadePorBlocoTests
{
    // Identidade técnica e vínculos internos são repostos; não são o conteúdo congelado.
    private static readonly string[] MetadadosInternos =
    [
        "Id", "CreatedAt", "UpdatedAt", "DomainEvents", "ProcessoSeletivoId", "EtapaProcessoId", "FaseCronogramaId",
        "AtendimentoEspecializadoId", "ConfiguracaoDistribuicaoVagasId", "ConfiguracaoDoFadaId", "ConfiguracaoClassificacaoId",
        "ConfiguracaoCascataRemanejamentoId", "GrupoPesoAreaEnemCongeladoId", "BancaRequeridaId", "RegraDeComprovacaoId",
        "GrupoColetadoId", "FormularioProcessoId", "FormularioId", "DadoColetadoId", "ConfiguracaoDerivacaoDadoId", "RegraDerivacaoConfiguradaId",
    ];

    [Fact]
    public void Reidratar_Cronograma_ConservaDeclaracao()
    {
        (ConfiguracaoDeclarada d, ConfiguracaoPublicada g) = Ler();

        Conferir(new { d.Cronograma.Localidade, d.Cronograma.AlgoritmoContagemPrazo, d.Cronograma.CronogramaFases },
            new { g.Cronograma.Localidade, g.Cronograma.AlgoritmoContagemPrazo, g.Cronograma.CronogramaFases });
        foreach (BancaRequerida banca in d.Cronograma.CronogramaFases.SelectMany(static fase => fase.BancasRequeridas))
            Conferir(d.Cronograma.ConferenciasDasBancas.Buscar(banca.Chave)!, g.Cronograma.ConferenciasDasBancas.Buscar(banca.Chave)!);
        g.Cronograma.CronogramaFases.Select(static f => f.Codigo).Should().Equal(d.Cronograma.CronogramaFases.OrderBy(static f => f.Ordem).Select(static f => f.Codigo));
        g.IdentificadorLegivel.Should().Be(d.Identidade.IdentificadorLegivel);
    }

    [Fact]
    public void Reidratar_Avaliacao_ConservaDeclaracao()
    {
        (ConfiguracaoDeclarada d, ConfiguracaoPublicada g) = Ler();

        Conferir(new { d.Avaliacao.Etapas, d.Avaliacao.CriteriosDesempate, d.Avaliacao.Classificacao },
            new { g.Avaliacao.Etapas, g.Avaliacao.CriteriosDesempate, g.Avaliacao.Classificacao });
        foreach (BancaDaEtapa banca in d.Avaliacao.Etapas.SelectMany(static etapa => etapa.Bancas))
            Conferir(d.Avaliacao.ConferenciasDasBancas.Buscar(banca.Chave)!, g.Avaliacao.ConferenciasDasBancas.Buscar(banca.Chave)!);
        g.Avaliacao.Etapas.Select(static e => e.Ordem).Should().Equal(d.Avaliacao.Etapas.OrderBy(static e => e.Ordem).Select(static e => e.Ordem));
    }

    [Fact]
    public void Reidratar_Vagas_ConservaDeclaracao()
    {
        (ConfiguracaoDeclarada d, ConfiguracaoPublicada g) = Ler();

        Conferir(new { d.Vagas.DistribuicaoVagas, d.Vagas.OpcoesDeCurso.Numero, d.Vagas.Fada, d.Vagas.AtendimentoEspecializado },
            new { g.Vagas.DistribuicaoVagas, g.Vagas.OpcoesDeCurso.Numero, g.Vagas.Fada, g.Vagas.AtendimentoEspecializado });
        g.Vagas.Preenchimento.Should().BeEquivalentTo(d.Vagas.Preenchimento, opcoes => opcoes
            .ExcludingMembersNamed(MetadadosInternos.Concat(["PreenchimentoDasVagasId", "LinhaDeRemanejamentoId"]).ToArray())
            .WithStrictOrdering());
    }

    [Fact]
    public void Reidratar_Exigencias_ConservaDeclaracaoEIdentidadesCongeladas()
    {
        (ConfiguracaoDeclarada d, ConfiguracaoPublicada g) = Ler();

        Conferir(d.Exigencias, new { g.Exigencias.DocumentosExigidos, g.Exigencias.RegrasDeComprovacao });
        g.Exigencias.RegrasDeComprovacao.Select(static n => (n.Id, n.DocumentoExigidoId, n.RegraQueContemId)).Should()
            .BeEquivalentTo(d.Exigencias.RegrasDeComprovacao.Select(static n => (n.Id, n.DocumentoExigidoId, n.RegraQueContemId)));
        g.Exigencias.DocumentosExigidos.Select(static e => e.Id).Should().BeEquivalentTo(d.Exigencias.DocumentosExigidos.Select(static e => e.Id));
    }

    [Fact]
    public void Reidratar_Coleta_ConservaCamposGruposEFormularios()
    {
        (ConfiguracaoDeclarada d, ConfiguracaoPublicada g) = Ler();

        Conferir(new { Campos = d.Coleta.Itens, d.Coleta.GruposColetados, d.Coleta.Formularios, d.Coleta.TermosExigidos },
            new { Campos = g.Coleta.Itens, g.Coleta.GruposColetados, g.Coleta.Formularios, g.Coleta.TermosExigidos });
        Conferir(new { d.Coleta.OpcoesDeclaradas, d.Coleta.RegrasDerivacao, d.Coleta.ReferenciaTemporalDados },
            new { g.Coleta.OpcoesDeclaradas, g.Coleta.RegrasDerivacao, g.Coleta.ReferenciaTemporalDados });
        g.Coleta.Itens.Select(static f => f.DadoCodigo).Should().Equal(d.Coleta.Itens.OrderBy(static f => f.Ordem).Select(static f => f.DadoCodigo));
    }

    [Fact]
    public void Reidratar_DivulgacaoETaxa_ConservaDeclaracao()
    {
        (ConfiguracaoDeclarada d, ConfiguracaoPublicada g) = Ler();

        Conferir(d.DivulgacaoETaxa, new { g.DivulgacaoETaxa.ConfiguracaoDivulgacao, g.DivulgacaoETaxa.ConfiguracaoTaxaInscricao });
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void DerivacoesEfetivas_ComOuSemOferta_ConservaRegras(int indice)
    {
        (ConfiguracaoDeclarada d, ConfiguracaoPublicada g) = Ler();
        Guid[] ofertas = indice < 0 ? [] : [d.Vagas.DistribuicaoVagas[indice].OfertaCursoOrigemId];
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> distribuicoes = DerivacoesDaOferta.DistribuicaoDasOfertas(d.Vagas.DistribuicaoVagas, ofertas);

        Conferir(DerivacoesDaOferta.Efetivas(d.Coleta.RegrasDerivacao, distribuicoes), g.DerivacoesEfetivas(ofertas));
    }

    private static (ConfiguracaoDeclarada Declarada, ConfiguracaoPublicada Lida) Ler()
    {
        ProcessoSeletivo processo = ExemploDeProcessoSeletivoProcessoRico.ProcessoRico(comRegrasDeComprovacao: true);
        SnapshotCanonico documento = ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(ExemploDeProcessoSeletivoEntrada.Entrada(processo));
        ConfiguracaoPublicada lida = ApoioDoEnvelopeCodec.Reidratado(ExemploDeProcessoSeletivoEntrada.VersaoDeAbertura(processo, documento.Bytes)).Configuracao;
        return (processo.Declaracao(), lida);
    }

    // O envelope canoniza os conjuntos de uma DNF: OU, E e alternativas de ALGUM_DE/NENHUM_DE.
    // Compare o conteúdo e o agrupamento das cláusulas, sem atribuir significado à ordem desses conjuntos.
    private static string[] ClausulasCanonicas(IEnumerable<(int Clausula, string Dado, Operador Operador, JsonElement Valor)> linhas) =>
        [.. linhas.GroupBy(static linha => linha.Clausula)
            .Select(static grupo => JsonSerializer.Serialize(grupo.Select(static linha => CondicaoCanonica(linha.Dado, linha.Operador, linha.Valor)).Order(StringComparer.Ordinal)))
            .Order(StringComparer.Ordinal)];

    private static string CondicaoCanonica(string dado, Operador operador, JsonElement valor)
    {
        string conteudo = operador is Operador.AlgumDe or Operador.NenhumDe
            ? JsonSerializer.Serialize(valor.EnumerateArray().Select(static item => item.GetRawText()).Order(StringComparer.Ordinal))
            : valor.GetRawText();
        return JsonSerializer.Serialize(new { Dado = dado.Normalize(), Operador = operador, Valor = conteudo });
    }

    private static string[] ClausulasCanonicas(PredicadoDnf predicado) =>
        ClausulasCanonicas(predicado.Clausulas.SelectMany(static (clausula, indice) =>
            clausula.Condicoes.Select(condicao => (indice, condicao.Dado, condicao.Operador, condicao.Valor))));

    private static void ConferirPredicado(PredicadoDnf? lido, PredicadoDnf? esperado)
    {
        if (lido is null || esperado is null)
        {
            (lido is null).Should().Be(esperado is null, "um predicado ausente só é igual a outro predicado ausente");
            return;
        }

        ClausulasCanonicas(lido).Should().Equal(ClausulasCanonicas(esperado));
    }

    private static void Conferir(object esperado, object lido) =>
        lido.Should().BeEquivalentTo(esperado, opcoes => opcoes.ExcludingMembersNamed(MetadadosInternos).AllowingInfiniteRecursion()
            .Using<PredicadoDnf>(comparacao => ConferirPredicado(comparacao.Subject, comparacao.Expectation)).WhenTypeIs<PredicadoDnf>()
            .Using<CondicaoDnf>(comparacao => CondicaoCanonica(comparacao.Subject.Dado, comparacao.Subject.Operador, comparacao.Subject.Valor).Should()
                .Be(CondicaoCanonica(comparacao.Expectation.Dado, comparacao.Expectation.Operador, comparacao.Expectation.Valor))).WhenTypeIs<CondicaoDnf>()
            .Using<IReadOnlyCollection<CondicaoPrecondicaoDado>>(comparacao =>
                ClausulasCanonicas(comparacao.Subject.Select(static c => (c.Clausula, c.Dado, c.Operador, c.Valor))).Should()
                    .Equal(ClausulasCanonicas(comparacao.Expectation.Select(static c => (c.Clausula, c.Dado, c.Operador, c.Valor)))))
                .When(info => info.Path.EndsWith(".Precondicoes", StringComparison.Ordinal))
            .Using<JsonElement>(comparacao => JsonElement.DeepEquals(comparacao.Subject, comparacao.Expectation).Should().BeTrue()).WhenTypeIs<JsonElement>()
            .Using<string>(comparacao => (comparacao.Subject?.Normalize()).Should().Be(comparacao.Expectation?.Normalize())).WhenTypeIs<string>());
}
