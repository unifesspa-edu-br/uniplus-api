namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

public sealed class ParteRecusadaPorInteiraNosItensDasEtapasTests
{
    [Theory]
    [InlineData("etapas_em_conjunto")]
    [InlineData("cronograma_ancora_do_recurso_da_etapa")]
    public void Item_EtapaDeTipoInexistente_CitaNomeEFicaPendente(string codigo)
    {
        EtapasLidas lidas = Ler(Etapa(0, "primeira"), Etapa(1, "segunda"), Etapa(2, "terceira", tipo: "INEXISTENTE"));
        ItemConformidade item = Item(lidas, codigo);

        lidas.Etapas.Should().HaveCount(2);
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: \"Prova objetiva de exemplo\")");
    }

    [Theory]
    [InlineData("etapas_em_conjunto")]
    [InlineData("cronograma_ancora_do_recurso_da_etapa")]
    public void Item_EtapaRecusadaSemNome_CitaPosicao(string codigo)
    {
        EtapaNoDocumento recusada = Etapa(2, "terceira", tipo: "INEXISTENTE");
        recusada = recusada with { Identificacao = recusada.Identificacao with { Nome = null } };
        ItemConformidade item = Item(Ler(Etapa(0, "primeira"), Etapa(1, "segunda"), recusada), codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: etapa na posição 3 da lista de etapas do documento)");
    }

    [Theory]
    [InlineData("etapas_em_conjunto", "Etapas: as etapas não repetem identificador nem ordem e compõem a nota final")]
    [InlineData("cronograma_ancora_do_recurso_da_etapa", "Cronograma: o prazo de cada recurso da etapa começa na publicação de um produto preliminar da própria etapa")]
    public void Item_SemEtapaRecusada_MantemDecisaoETexto(string codigo, string mensagem)
    {
        ItemConformidade item = Item(Ler(Etapa(0, "primeira"), Etapa(1, "segunda")), codigo);

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().Be(mensagem);
    }

    [Theory]
    [InlineData("etapas_em_conjunto")]
    [InlineData("cronograma_ancora_do_recurso_da_etapa")]
    public void Item_ParteDeEtapaAceitaRecusada_NaoTrataComoEtapaInteira(string codigo)
    {
        EtapasLidas lidas = Ler(Etapa(0, "primeira", fase: "inexistente"), Etapa(1, "segunda"));
        ItemConformidade item = Item(lidas, codigo);

        lidas.Etapas.Should().HaveCount(2);
        Origem(lidas).PartesRecusadas.Should().NotBeEmpty();
        item.Ok.Should().BeTrue();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Fact]
    public void Conjunto_AceitasNaoCompoemERecusadaCompoe_SuspendeCausa()
    {
        EtapaNoDocumento primeira = SemNota(Etapa(0, "primeira"));
        EtapaNoDocumento segunda = SemNota(Etapa(1, "segunda"));
        EtapasLidas lidas = Ler(primeira, segunda, Etapa(2, "terceira", tipo: "INEXISTENTE"));
        EtapasDoProcesso etapas = EtapasDoProcesso.Das(lidas.Etapas, Origem(lidas));

        etapas.Conferir().Should().NotContain(causa => causa.Error.Code == "ProcessoSeletivo.NenhumaEtapaComponeNota");
        etapas.ItemDasEtapasEmConjunto().Ok.Should().BeFalse();
        etapas.ItemDasEtapasEmConjunto().Mensagem.Should().EndWith("(etapas com declaração recusada: \"Prova objetiva de exemplo\")");
        EtapasDoProcesso.Das(lidas.Etapas).Conferir().Should().Contain(causa => causa.Error.Code == "ProcessoSeletivo.NenhumaEtapaComponeNota");
    }

    [Fact]
    public void Conjunto_OrdemRepetidaEntreAceitasComEtapaRecusada_ContinuaRecusando()
    {
        EtapasLidas lidas = Ler(Etapa(0, "primeira"), Etapa(1, "segunda"), Etapa(2, "terceira", tipo: "INEXISTENTE"));
        EtapaDeclarada primeira = new ModeloDeEtapa("Primeira").Declarar();
        EtapaDeclarada segunda = new ModeloDeEtapa("Segunda").Declarar();
        EtapasDoProcesso etapas = new([primeira, segunda]) { EtapasRecusadasPelaLeitura = EtapasDoProcesso.Das(lidas.Etapas, Origem(lidas)).EtapasRecusadasPelaLeitura };

        etapas.Conferir().Select(static causa => causa.Error.Code).Should().Equal("ProcessoSeletivo.OrdemEtapaDuplicada");
        etapas.ItemDasEtapasEmConjunto().Ok.Should().BeFalse();
    }

    private static ItemConformidade Item(EtapasLidas lidas, string codigo) =>
        ItensDoCronograma.Avaliar(Lida([], lidas.Etapas, Origem(lidas)), CadastrosDeTeste.Padrao).Single(item => item.Codigo == codigo);
}
