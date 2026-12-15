namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ApoioDosVinculosDePreAnalise;
using static DeclaracoesAdotadasDeTeste;

public sealed class PreAnaliseDaFaseDestinoTests
{
    private static FaseCronograma Fase(string nome, int ordem, string? chave) => FaseCronograma.Adotar(
        ChaveLocal.Criar(nome).Value!, new ModeloDeFase("FASE", ordem).Origem(),
        new DecisoesDeCronogramaDaFase(ordem, null, null, null) { EtapaDePreAnaliseChave = chave },
        new PublicacoesDaFase([], null), []);

    [Theory]
    [InlineData(null)]
    [InlineData("Chave Invalida")]
    public void Conferir_SemChaveOuFormatoRecusado_NaoRecusa(string? chave)
    {
        ConfiguracaoDeclarada configuracao = Lida([Fase("fase", 1, chave)], [Conferencia("conferir", 1)], OrigemNoDocumento.Identidade);
        ConferenciaDosVinculosDePreAnalise.Conferir(configuracao).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FaseIndicaConferenciaSemProdutora_RecusaNaEtapa()
    {
        ConfiguracaoDeclarada configuracao = Lida([Fase("fase", 1, "conferir")], [Conferencia("conferir", 1)], OrigemNoDocumento.Identidade);
        FieldError recusa = ConferenciaDosVinculosDePreAnalise.Conferir(configuracao).Should().ContainSingle().Which;
        recusa.Field.Should().Be("etapas[0]");
        recusa.Error.Code.Should().Be(Vinculo);
        recusa.Error.Message.Should().Contain("precisa indicar a fase ou a etapa que fornece os dados");
        Campos(PonteiroNoDocumento.Converter([recusa], OrigemNoDocumento.Identidade)).Should().Equal("/etapas/0");
    }

    [Fact]
    public void Conferir_EtapaIndicaConferenciaSemProdutora_RecusaNaEtapa()
    {
        ConfiguracaoDeclarada configuracao = Lida([], [Conferencia("conferir", 1), Analise("analise", 2, "conferir")], OrigemNoDocumento.Identidade);
        Campos(ConferenciaDosVinculosDePreAnalise.Conferir(configuracao)).Should().Equal("etapas[0]");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_FormularioDaProdutora_ConfereFase(bool outraFase)
    {
        ProcessoSeletivo processo = Processo(["producao"], Etapa("producao", CaraterEtapa.Classificatoria, 1));
        FaseCronograma fase = processo.CronogramaFases.Single();
        FaseCronograma outra = new ModeloDeFase("OUTRA", 2).Criar();
        EtapaProcesso produtora = Etapa("producao", CaraterEtapa.Classificatoria, 1, faseCodigo: outraFase ? outra.Codigo : fase.Codigo);
        ConfiguracaoDeclarada configuracao = Lida([fase, outra], [produtora, Conferencia("conferir", 2, new(null, "producao", null)),
            Analise("analise", 3, "conferir")], OrigemNoDocumento.Identidade, processo.Declaracao());
        IReadOnlyList<FieldError> recusas = ConferenciaDosVinculosDePreAnalise.Conferir(configuracao);
        Campos(recusas).Should().Equal(outraFase ? ["formularios[0].etapaProdutoraChave"] : []);
        recusas.Select(static r => r.Error.Code).Should().OnlyContain(c => c == Vinculo);
        Campos(PonteiroNoDocumento.Converter(recusas, OrigemNoDocumento.Identidade)).Should()
            .Equal(outraFase ? ["/formularios/0/etapaProdutoraChave"] : []);
    }

    [Fact]
    public void Conferir_FaseIndicaConferenciaComProdutoraDeFase_NaoRecusa()
    {
        ConfiguracaoDeclarada configuracao = Lida([Fase("fase", 1, "conferir")],
            [Conferencia("conferir", 1, new("fase", null, null))], OrigemNoDocumento.Identidade);
        ConferenciaDosVinculosDePreAnalise.Conferir(configuracao).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_ProdutoraAusenteEOutroDestinoInvalido_AcumulaNaOrdem()
    {
        ConfiguracaoDeclarada configuracao = Lida([Fase("a", 1, "ausente"), Fase("b", 2, "conferir")],
            [Conferencia("conferir", 1)], OrigemNoDocumento.Identidade);
        IReadOnlyList<FieldError> recusas = ConferenciaDosVinculosDePreAnalise.Conferir(configuracao);
        Campos(recusas).Should().Equal("fases[0].etapaDePreAnaliseChave", "etapas[0]");
        recusas.Select(static r => r.Error.Code).Should().Equal(Vinculo, Vinculo);
    }

    [Fact]
    public void Conferir_ConferenciaIndicadaComDuasProdutoras_NaoAcrescentaRecusa()
    {
        EtapaProcesso conferencia = Hidratada("conferir", CaraterEtapa.Conferencia, 1, new("fase", "producao", null));
        ConfiguracaoDeclarada configuracao = Lida([Fase("fase", 1, "conferir")], [conferencia], OrigemNoDocumento.Identidade);
        ConferenciaDosVinculosDePreAnalise.Conferir(configuracao).Should().BeEmpty();
        conferencia.Vinculos.Recusas().Should().ContainSingle();
    }

    [Theory]
    [InlineData("ausente", "não é de nenhuma etapa deste processo")]
    [InlineData("prova", "não é de uma etapa de conferência")]
    public void Conferir_DestinoIncoerente_RecusaNoCampo(string chave, string mensagem)
    {
        ConfiguracaoDeclarada configuracao = Lida([Fase("fase", 1, chave)], [Etapa("prova", CaraterEtapa.Classificatoria, 1)], OrigemNoDocumento.Identidade);
        FieldError recusa = ConferenciaDosVinculosDePreAnalise.Conferir(configuracao).Should().ContainSingle().Which;
        recusa.Field.Should().Be("fases[0].etapaDePreAnaliseChave");
        recusa.Error.Code.Should().Be(Vinculo);
        recusa.Error.Message.Should().Contain(mensagem).And.Contain($"nome-chave '{chave}'");
    }

    [Fact]
    public void Conferir_FasesEEtapaErradas_MantemOrdemECamposNoPutENoDocumento()
    {
        OrigemNoDocumento origem = new(new Dictionary<string, IReadOnlyList<int>> { ["fases"] = [1, 0] }, []);
        ConfiguracaoDeclarada configuracao = Lida([Fase("a", 1, "ausente"), Fase("b", 2, "prova")],
            [Etapa("prova", CaraterEtapa.Classificatoria, 1), Analise("analise", 2, "ausente")], origem);
        IReadOnlyList<FieldError> recusas = ConferenciaDosVinculosDePreAnalise.Conferir(configuracao);
        Campos(recusas).Should().Equal("fases[1].etapaDePreAnaliseChave", "fases[0].etapaDePreAnaliseChave", "etapas[1].etapaDePreAnaliseChave");
        recusas.Select(static r => r.Error.Code).Should().Equal(Vinculo, Vinculo, Vinculo);
        Campos(PonteiroNoDocumento.Converter(recusas, origem)).Should().Equal("/cronograma/fases/0/etapaDePreAnaliseChave", "/cronograma/fases/1/etapaDePreAnaliseChave", "/etapas/1/etapaDePreAnaliseChave");
    }

    [Fact]
    public void Conferir_EtapaRecusada_SuspendeSomenteReferenciaAquelaChave()
    {
        OrigemNoDocumento origem = new(new Dictionary<string, IReadOnlyList<int>>(), [new("etapas", "recusada", 0, Causa("/etapas/0"))]);
        ConfiguracaoDeclarada configuracao = Lida([Fase("a", 1, "recusada"), Fase("b", 2, "ausente")], [], origem);
        Campos(ConferenciaDosVinculosDePreAnalise.Conferir(configuracao)).Should().Equal("fases[1].etapaDePreAnaliseChave");
    }
    [Fact]
    public void Conferir_ListaDasEtapasIndeterminada_SuspendeAsReferencias()
    {
        OrigemNoDocumento origem = ComPartesRecusadas("etapas");
        ConfiguracaoDeclarada configuracao = Lida([Fase("fase", 1, "ausente")], [], origem);
        ConferenciaDosVinculosDePreAnalise.Conferir(configuracao).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FaseEEtapaComMesmaChave_NaoFormaCircularidade()
    {
        ConfiguracaoDeclarada configuracao = Lida([Fase("conferir", 1, "conferir")], [Conferencia("conferir", 1, new("conferir", null, null))], OrigemNoDocumento.Identidade);
        ConferenciaDosVinculosDePreAnalise.Conferir(configuracao).Should().BeEmpty();
    }
    [Fact]
    public void Conferir_EntradaDoPut_ComAcumulo_MantemOrdemECodigos()
    {
        ConfiguracaoDeclarada configuracao = Lida([Fase("a", 1, "ausente"), Fase("b", 2, "prova")],
            [Etapa("prova", CaraterEtapa.Classificatoria, 1), Analise("analise", 2, "ausente")], OrigemNoDocumento.Identidade);
        IReadOnlyList<FieldError> recusas = ConferenciaDosVinculosDePreAnalise.Conferir(configuracao);
        Campos(recusas).Should().Equal("fases[0].etapaDePreAnaliseChave", "fases[1].etapaDePreAnaliseChave", "etapas[1].etapaDePreAnaliseChave");
        recusas.Select(static r => r.Error.Code).Should().Equal(Vinculo, Vinculo, Vinculo);
    }
}
