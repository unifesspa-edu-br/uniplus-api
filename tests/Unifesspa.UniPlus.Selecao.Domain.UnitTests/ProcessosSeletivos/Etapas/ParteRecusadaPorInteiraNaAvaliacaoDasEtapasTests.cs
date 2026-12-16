namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

public sealed class ParteRecusadaPorInteiraNaAvaliacaoDasEtapasTests
{
    private static readonly string[] Codigos =
    [
        "etapa_com_nota_sem_nota_maxima",
        "etapa_sem_nota_com_escala",
        "etapa_do_enem_com_escala",
        "nota_minima_da_regra_acima_da_nota_maxima",
        "etapa_com_nota_sem_forma_de_avaliacao",
        "etapa_sem_nota_com_forma_de_avaliacao",
        "etapa_sem_nota_com_itens_de_avaliacao",
        "etapa_com_itens_fora_da_nota_maxima",
        "etapa_humana_sem_regra_de_consolidacao",
        "etapa_humana_sem_passo_do_lancamento",
        "etapa_humana_sem_banca",
    ];

    [Theory]
    [InlineData(true, "(etapas com declaração recusada: \"Prova objetiva de exemplo\")")]
    [InlineData(false, "(etapas com declaração recusada: etapa na posição 3 da lista de etapas do documento)")]
    public void Avaliacao_EtapaRecusada_OsOnzeItensCitamAMesmaEtapa(bool comNome, string citacao)
    {
        EtapaNoDocumento recusada = Etapa(2, "terceira", tipo: "INEXISTENTE");
        recusada = recusada with { Identificacao = recusada.Identificacao with { Nome = comNome ? recusada.Identificacao.Nome : null } };
        ConfiguracaoDeclarada configuracao = Configuracao(Ler(Etapa(0, "primeira"), Etapa(1, "segunda"), recusada));
        ItemConformidade[] itens = Itens(configuracao);

        itens.Should().HaveCount(11).And.OnlyContain(item => !item.Ok && item.Mensagem.EndsWith(citacao, StringComparison.Ordinal));
        itens.Select(static item => item.Mensagem[item.Mensagem.LastIndexOf('(')..]).Should().OnlyContain(texto => texto == citacao);
        itens.Should().OnlyContain(static item => item.Mensagem.Split("com declaração recusada", StringSplitOptions.None).Length == 2);
        itens.Select(static item => item.Codigo).Should().OnlyHaveUniqueItems().And.HaveCount(11);
        ChecklistDeConformidade.CausasDeConformidade(configuracao).Count(causa => causa.Origem is not null && Codigos.Contains(causa.Origem)).Should().Be(11);
    }

    [Fact]
    public void Avaliacao_SemEtapaRecusada_MantemDecisoesETextos()
    {
        ItemConformidade[] itens = Itens(Configuracao(Ler(Etapa(0, "primeira"), Etapa(1, "segunda"))));

        itens.Should().OnlyContain(static item => item.Ok && !item.Mensagem.Contains("com declaração recusada", StringComparison.Ordinal));
        itens.Select(static item => item.Mensagem).Should().Equal(
            "Nota máxima de cada etapa com nota que não é do ENEM", "Nota máxima e passo só em etapa com nota",
            "Etapa de nota do ENEM sem nota máxima nem passo", "Nota mínima da regra de eliminação até a nota máxima da etapa",
            "Forma de avaliação de cada etapa com nota ou conceito que não é do ENEM", "Forma de avaliação e regra de consolidação só em etapa com nota ou conceito",
            "Itens de avaliação e escala de atendimento só em etapa com nota", "Soma das pontuações dos itens igual à nota máxima de cada etapa com itens",
            "Regra de consolidação de cada etapa de avaliação humana", "Passo do lançamento de cada etapa de avaliação humana com nota e sem escala de atendimento",
            "Ao menos uma banca em cada etapa de avaliação humana");
    }

    [Fact]
    public void Avaliacao_ParteDeEtapaAceitaRecusada_NaoTrataComoEtapaInteira()
    {
        EtapasLidas lidas = Ler(Etapa(0, "primeira", fase: "inexistente"), Etapa(1, "segunda"));
        ItemConformidade[] itens = Itens(Configuracao(lidas));

        lidas.Etapas.Should().HaveCount(2);
        Origem(lidas).PartesRecusadas.Should().NotBeEmpty();
        itens.Should().OnlyContain(static item => item.Ok && !item.Mensagem.Contains("com declaração recusada", StringComparison.Ordinal));
    }

    [Fact]
    public void Painel_EtapaRecusada_MantemSequenciaDosOnzeCodigos()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Ler(Etapa(0, "primeira"), Etapa(1, "segunda", tipo: "INEXISTENTE")));

        Itens(configuracao).Select(static item => item.Codigo).Should().Equal(Codigos);
    }

    private static ConfiguracaoDeclarada Configuracao(EtapasLidas lidas) => Lida([], lidas.Etapas, Origem(lidas));

    private static ItemConformidade[] Itens(ConfiguracaoDeclarada configuracao) =>
        [.. ChecklistDeConformidade.AvaliarConformidade(configuracao, CadastrosDeTeste.Padrao).Where(item => Codigos.Contains(item.Codigo))];
}
