namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

public sealed class ParteRecusadaPorInteiraNaCorrecaoEDivisorTests
{
    private const string Correcao = "etapa_correcao_independente_com_dois_corretores";
    private const string Divisor = "classificacao_divisor_media_invalido";
    private const string TextoCorrecao = "Etapa de tipo que exige correção independente com regra de consolidação de ao menos dois corretores distintos";
    private const string TextoDivisor = "Divisor da média (fórmula local)";
    private const string Citacao = "(etapas com declaração recusada: \"Prova objetiva de exemplo\")";

    [Theory]
    [InlineData(true, "(etapas com declaração recusada: \"Prova objetiva de exemplo\")")]
    [InlineData(false, "(etapas com declaração recusada: etapa na posição 3 da lista de etapas do documento)")]
    public void Correcao_EtapaRecusada_CitaEtapaEFicaPendente(bool comNome, string citacao)
    {
        EtapaNoDocumento recusada = Etapa(2, "terceira", tipo: "INEXISTENTE");
        recusada = recusada with { Identificacao = recusada.Identificacao with { Nome = comNome ? recusada.Identificacao.Nome : null } };
        ItemConformidade item = Item(Ler(Etapa(0, "primeira"), Etapa(1, "segunda"), recusada), Correcao);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().Be($"{TextoCorrecao} {citacao}");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("inexistente")]
    public void Correcao_SemEtapaInteiraRecusada_MantemDecisaoETexto(string? fase)
    {
        EtapasLidas lidas = Ler(Etapa(0, "primeira", fase: fase), Etapa(1, "segunda"));
        ItemConformidade item = Item(lidas, Correcao);

        lidas.Etapas.Should().HaveCount(2);
        if (fase is not null) Origem(lidas).PartesRecusadas.Should().NotBeEmpty();
        item.Ok.Should().BeTrue();
        item.Mensagem.Should().Be(TextoCorrecao);
    }

    [Fact]
    public void Divisor_ZeroComEtapaRecusada_ReprovaECitaEtapa()
    {
        EtapasLidas lidas = Ler(SemNota(Etapa(0, "primeira")), Etapa(1, "segunda", tipo: "INEXISTENTE"));
        ItemConformidade item = Item(lidas, Divisor);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().Be($"{TextoDivisor} {Citacao}");
    }

    [Fact]
    public void Divisor_ZeroSemEtapaRecusada_ReprovaSemCitacao()
    {
        ItemConformidade item = Item(Ler(SemNota(Etapa(0, "primeira"))), Divisor);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().Be(TextoDivisor);
    }

    [Fact]
    public void Divisor_ValidoComEtapaRecusada_PermaneceConformeSemCitacao()
    {
        ItemConformidade item = Item(Ler(Etapa(0, "primeira"), Etapa(1, "segunda", tipo: "INEXISTENTE")), Divisor);

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().Be(TextoDivisor);
    }

    [Fact]
    public void Painel_EtapaRecusada_MantemSequenciaECodigos()
    {
        EtapasLidas recusada = Ler(Etapa(0, "primeira"), Etapa(1, "segunda"), Etapa(2, "terceira", tipo: "INEXISTENTE"));
        ConfiguracaoDeclarada configuracao = Configuracao(recusada);
        ConfiguracaoDeclarada semRecusa = new(configuracao.Identidade, configuracao.Cronograma, configuracao.Avaliacao,
            configuracao.Vagas, configuracao.Exigencias, configuracao.Coleta, configuracao.DivulgacaoETaxa);

        ItensEstruturaisDeConformidade.Avaliar(configuracao).Select(static item => item.Codigo)
            .Should().Equal(ItensEstruturaisDeConformidade.Avaliar(semRecusa).Select(static item => item.Codigo));
        ItensDoCronograma.Avaliar(configuracao, CadastrosDeTeste.Padrao).Select(static item => item.Codigo)
            .Should().Equal(ItensDoCronograma.Avaliar(semRecusa, CadastrosDeTeste.Padrao).Select(static item => item.Codigo));
    }

    private static EtapaNoDocumento SemNota(EtapaNoDocumento etapa) => etapa with
    {
        Identificacao = etapa.Identificacao with { Carater = CaraterEtapa.Eliminatoria, Peso = null },
        Avaliacao = etapa.Avaliacao with { NotaMaxima = null, Forma = null },
    };

    private static ItemConformidade Item(EtapasLidas lidas, string codigo) =>
        Itens(lidas).Single(item => item.Codigo == codigo);

    private static IReadOnlyList<ItemConformidade> Itens(EtapasLidas lidas) =>
        ChecklistDeConformidade.AvaliarConformidade(Configuracao(lidas), CadastrosDeTeste.Padrao);

    private static ConfiguracaoDeclarada Configuracao(EtapasLidas lidas)
    {
        ConfiguracaoDeclarada raiz = ProcessoConformeFactory.Criar().Declaracao();
        ConfiguracaoClassificacao classificacao = ConfiguracaoClassificacao.Criar(ApoioDaConfiguracaoClassificacao.DeclaracaoMediaPonderada()).Value!;
        return new ConfiguracaoDeclarada(raiz.Identidade, raiz.Cronograma,
            new AvaliacaoDeclarada(lidas.Etapas, [], classificacao), raiz.Vagas, raiz.Exigencias, raiz.Coleta, raiz.DivulgacaoETaxa)
        { Origem = Origem(lidas) };
    }
}
