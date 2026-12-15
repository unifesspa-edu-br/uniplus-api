namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ApoioDosVinculosDePreAnalise;

public sealed class ConferenciaDosVinculosDePreAnaliseTests
{
    [Fact]
    public void Conferir_SemNenhumVinculo_NaoRecusaNada() =>
        Conferir(Processo(Etapa("prova", CaraterEtapa.Classificatoria, 1), Conferencia("conferir", 2))).Should().BeEmpty();

    [Fact]
    public void Conferir_VinculosCompletosEValidos_NaoRecusaNada()
    {
        ProcessoSeletivo processo = Processo(
            ["producao"],
            Etapa("producao", CaraterEtapa.Classificatoria, 1),
            Conferencia("conferir", 2, new(ChaveDaFase, null, null)),
            Conferencia("conferir_etapa", 3, new(null, "producao", null)),
            Analise("analise", 4, "conferir"));

        Conferir(processo).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FaseProdutoraInexistente_RecusaNoCampoDaEtapaCitandoValorELugar()
    {
        ProcessoSeletivo processo = Processo(Conferencia("conferir", 1, new("fase_que_nao_existe", null, null)));

        FieldError recusa = Conferir(processo).Should().ContainSingle().Which;

        recusa.Field.Should().Be("etapas[0].faseProdutoraChave");
        recusa.Error.Code.Should().Be(Vinculo);
        recusa.Error.Message.Should().Contain("nome-chave 'fase_que_nao_existe'").And.Contain("etapa de nome-chave 'conferir'").And.Contain("não é de nenhuma fase deste processo");
    }

    [Fact]
    public void Conferir_EtapaProdutoraInexistente_Recusa()
    {
        ProcessoSeletivo processo = Processo(Conferencia("conferir", 1, new(null, "etapa_que_nao_existe", null)));

        Campos(Conferir(processo)).Should().Equal("etapas[0].etapaProdutoraChave");
    }

    [Fact]
    public void Conferir_EtapaProdutoraQueNaoExisteMasEChaveDeFase_Recusa()
    {
        ProcessoSeletivo processo = Processo(Conferencia("conferir", 1, new(null, ChaveDaFase, null)));

        Campos(Conferir(processo)).Should().Equal("etapas[0].etapaProdutoraChave");
    }

    [Fact]
    public void Conferir_AnaliseApontandoEtapaQueNaoEConferencia_Recusa()
    {
        ProcessoSeletivo processo = Processo(Etapa("prova", CaraterEtapa.Classificatoria, 1), Analise("analise", 2, "prova"));

        FieldError recusa = Conferir(processo).Should().ContainSingle().Which;

        recusa.Field.Should().Be("etapas[1].etapaDePreAnaliseChave");
        recusa.Error.Message.Should().Contain("não é de uma etapa de conferência");
    }

    [Fact]
    public void Conferir_AnaliseApontandoEtapaInexistente_Recusa()
    {
        ProcessoSeletivo processo = Processo(Analise("analise", 1, "nao_existe"));

        Campos(Conferir(processo)).Should().Equal("etapas[0].etapaDePreAnaliseChave");
    }

    [Fact]
    public void Conferir_ProdutoraDeclaradaEmEtapaQueNaoEConferencia_Recusa()
    {
        ProcessoSeletivo processo = Processo(Etapa("prova", CaraterEtapa.Classificatoria, 1, new(ChaveDaFase, null, null)));

        FieldError recusa = Conferir(processo).Should().ContainSingle().Which;

        recusa.Field.Should().Be("etapas[0].faseProdutoraChave");
        recusa.Error.Message.Should().Contain("só a etapa de conferência indica de onde vêm os dados");
    }

    [Fact]
    public void Conferir_EtapaDeConferenciaComPreAnalise_Recusa()
    {
        ProcessoSeletivo processo = Processo(Conferencia("conferir", 1, new(null, null, "conferir")));

        Campos(Conferir(processo)).Should().Equal("etapas[0].etapaDePreAnaliseChave");
    }

    [Fact]
    public void Conferir_ConferenciaQueTemComoProdutoraAEtapaDeAnaliseQueApontaParaEla_RecusaAReferenciaCircular()
    {
        ProcessoSeletivo processo = Processo(Conferencia("conferir", 1, new(null, "analise", null)), Analise("analise", 2, "conferir"));

        IReadOnlyList<FieldError> recusas = Conferir(processo);

        Campos(recusas).Should().Equal("etapas[0].etapaProdutoraChave", "etapas[1].etapaDePreAnaliseChave");
        recusas.Select(static r => r.Error.Message).Should().OnlyContain(m => m.Contains("depende dela mesma, direta ou por outra etapa", StringComparison.Ordinal));
    }

    [Fact]
    public void Conferir_EtapaProdutoraDeSiMesma_RecusaAReferenciaCircular()
    {
        ProcessoSeletivo processo = Processo(Conferencia("conferir", 1, new(null, "conferir", null)));

        Conferir(processo).Should().ContainSingle().Which.Error.Message.Should().Contain("depende dela mesma, direta ou por outra etapa");
    }

    [Fact]
    public void Conferir_DuasProdutorasNaMesmaEtapa_NaoConferePelaProdutora()
    {
        ProcessoSeletivo processo = Processo(Hidratada("conferir", CaraterEtapa.Conferencia, 1, new("fase_que_nao_existe", "etapa_que_nao_existe", null)));

        Conferir(processo).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FormularioApontandoEtapaInexistente_Recusa()
    {
        ProcessoSeletivo processo = Processo(["nao_existe"], Etapa("prova", CaraterEtapa.Classificatoria, 1));

        FieldError recusa = Conferir(processo).Should().ContainSingle().Which;

        recusa.Field.Should().Be("formularios[0].etapaProdutoraChave");
        recusa.Error.Message.Should().Contain("formulário \"FORM_0\"").And.Contain("não é de nenhuma etapa deste processo");
    }

    [Fact]
    public void Conferir_FormularioComProdutoraQueEFase_RecusaPorqueSoEtapaProduzFormulario()
    {
        ProcessoSeletivo processo = Processo([ChaveDaFase], Etapa("prova", CaraterEtapa.Classificatoria, 1));

        Conferir(processo).Should().ContainSingle().Which.Error.Message.Should().Contain("só etapa produz formulário");
    }

    [Fact]
    public void Conferir_ChaveLongaInexistente_CitaOValorCortadoEmSessentaCaracteresComReticencias()
    {
        string longa = new('a', ChaveLocal.ComprimentoMaximo);
        ProcessoSeletivo processo = Processo(Analise("analise", 1, longa));

        string mensagem = Conferir(processo).Should().ContainSingle().Which.Error.Message;

        mensagem.Should().Contain($"nome-chave '{new string('a', 59)}…'").And.NotContain(longa);
    }

    [Fact]
    public void Conferir_ChaveForaDoFormatoDeChaveLocal_NaoGeraEstaCausa()
    {
        ProcessoSeletivo processo = Processo(["Chave Invalida"], Etapa("prova", CaraterEtapa.Classificatoria, 1));

        Conferir(processo).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_VariasRecusas_AcumulaNaOrdemDoFormularioDepoisDaEtapaComProdutoraAntesDaPreAnalise()
    {
        ProcessoSeletivo processo = Processo(
            ["nao_existe_a", ChaveDaFase],
            Etapa("prova", CaraterEtapa.Classificatoria, 1),
            Conferencia("conferir", 2, new("fase_inexistente", null, null)),
            Etapa("outra", CaraterEtapa.Classificatoria, 3, new(null, null, "prova")));

        Campos(Conferir(processo)).Should().Equal(
            "formularios[0].etapaProdutoraChave", "formularios[1].etapaProdutoraChave",
            "etapas[1].faseProdutoraChave", "etapas[2].etapaDePreAnaliseChave");
    }

    [Fact]
    public void ConferenciaDaConfiguracao_VinculoIncoerente_EntraNasCausasQueImpedemCongelar()
    {
        ProcessoSeletivo processo = Processo(Analise("analise", 1, "nao_existe"));

        ApoioDasBancasDoProcesso.CodigosDaConferencia(processo, ApoioDasBancasDoProcesso.Corretores()).Should().Contain(Vinculo);
    }
}
