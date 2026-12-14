namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;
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
    [InlineData("conferir")]
    [InlineData("Chave Invalida")]
    public void Conferir_SemChaveOuDestinoValidoOuFormatoRecusado_NaoRecusa(string? chave)
    {
        ConfiguracaoDeclarada configuracao = Lida([Fase("fase", 1, chave)], [Conferencia("conferir", 1)], OrigemNoDocumento.Identidade);
        ConferenciaDosVinculosDePreAnalise.Conferir(configuracao).Should().BeEmpty();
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
        ConfiguracaoDeclarada configuracao = Lida([Fase("conferir", 1, "conferir")], [Conferencia("conferir", 1)], OrigemNoDocumento.Identidade);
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
