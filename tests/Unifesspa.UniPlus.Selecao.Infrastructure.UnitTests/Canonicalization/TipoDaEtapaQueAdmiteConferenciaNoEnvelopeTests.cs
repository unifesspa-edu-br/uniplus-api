namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class TipoDaEtapaQueAdmiteConferenciaNoEnvelopeTests
{
    [Fact]
    public void EtapaDeConferencia_TipoQueAdmiteSoConferencia_FazIdaEVoltaPeloEnvelope()
    {
        JsonObject documento = Documento(EtapaDeConferencia());
        LeitorEnvelope leitor = new();

        EtapaProcesso lida = LeituraDasEtapas.LerEtapas(leitor, documento).Single(e => e.Carater == CaraterEtapa.Conferencia);

        leitor.Falhou.Should().BeFalse();
        lida.Carater.Should().Be(CaraterEtapa.Conferencia);
        lida.TipoEtapa.AdmiteConferencia.Should().BeTrue();
        lida.TipoEtapa.AdmitePontuacao.Should().BeFalse();
        lida.TipoEtapa.AdmiteEliminacao.Should().BeFalse();
    }

    [Fact]
    public void Escritor_GravaAChaveComoBooleanoObrigatorio()
    {
        JsonObject tipo = Documento(EtapaDeConferencia())["etapas"]![1]!["tipoEtapa"]!.AsObject();

        tipo["admiteConferencia"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public void Versao0059_SemAChave_ReidrataComFalse()
    {
        JsonObject etapa = EtapaComTipo(admiteConferencia: false);
        etapa["tipoEtapa"]!.AsObject().Remove("admiteConferencia");
        LeitorEnvelope leitor = new("0.0.59");

        TipoEtapaSnapshot? tipo = LeituraDoTipoDaEtapa.Ler(leitor, etapa, "etapa");

        leitor.Falhou.Should().BeFalse();
        tipo!.AdmiteConferencia.Should().BeFalse();
    }

    [Theory]
    [InlineData("0.0.60")]
    [InlineData("0.0.61")]
    public void Versoes0060E0061_SemAChave_EhEnvelopeMalformado(string versao)
    {
        JsonObject etapa = EtapaComTipo(admiteConferencia: false);
        etapa["tipoEtapa"]!.AsObject().Remove("admiteConferencia");
        LeitorEnvelope leitor = new(versao);

        LeituraDoTipoDaEtapa.Ler(leitor, etapa, "etapa");

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("admiteConferencia");
    }

    [Fact]
    public void Versao0059_ComAChave_EhEnvelopeMalformado()
    {
        JsonObject etapa = EtapaComTipo(admiteConferencia: true);
        LeitorEnvelope leitor = new("0.0.59");

        LeituraDoTipoDaEtapa.Ler(leitor, etapa, "etapa");

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("admiteConferencia").And.Contain("não pertence a esta versão");
    }

    [Theory]
    [InlineData("0.0.60")]
    [InlineData("0.0.61")]
    public void Versoes0060E0061_ChaveNula_EhEnvelopeMalformado(string versao)
    {
        JsonObject etapa = EtapaComTipo(admiteConferencia: false);
        etapa["tipoEtapa"]!["admiteConferencia"] = null;
        LeitorEnvelope leitor = new(versao);

        LeituraDoTipoDaEtapa.Ler(leitor, etapa, "etapa");

        leitor.Falhou.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tipo_VersoesDoEnvelope_RespeitamDeclaracaoDeConferencia(bool comChave)
    {
        JsonObject etapa = EtapaComTipo(admiteConferencia: true);
        if (!comChave) etapa["tipoEtapa"]!.AsObject().Remove("admiteConferencia");
        LeitorEnvelope anterior = new("0.0.59");
        LeitorEnvelope sessenta = new("0.0.60");
        LeitorEnvelope sessentaEUm = new("0.0.61");

        TipoEtapaSnapshot? antigo = LeituraDoTipoDaEtapa.Ler(anterior, etapa, "etapa");
        TipoEtapaSnapshot? lido = LeituraDoTipoDaEtapa.Ler(sessenta, etapa, "etapa");
        TipoEtapaSnapshot? lidoAtual = LeituraDoTipoDaEtapa.Ler(sessentaEUm, etapa, "etapa");

        ConferirTipo(comChave, anterior, sessenta, sessentaEUm, antigo, lido, lidoAtual);
    }

    private static void ConferirTipo(bool comChave, LeitorEnvelope anterior, LeitorEnvelope sessenta, LeitorEnvelope sessentaEUm,
        TipoEtapaSnapshot? antigo, TipoEtapaSnapshot? lido, TipoEtapaSnapshot? lidoAtual)
    {
        sessenta.Falhou.Should().Be(!comChave);
        sessentaEUm.Falhou.Should().Be(sessenta.Falhou);
        anterior.Falhou.Should().Be(comChave);
        if (comChave)
        {
            lido!.AdmiteConferencia.Should().BeTrue();
            lidoAtual!.AdmiteConferencia.Should().Be(lido.AdmiteConferencia);
            anterior.Erro.Message.Should().Contain("admiteConferencia").And.Contain("não pertence");
            return;
        }

        antigo!.AdmiteConferencia.Should().BeFalse();
        sessenta.Erro.Message.Should().Contain("admiteConferencia");
        sessentaEUm.Erro.Message.Should().Be(sessenta.Erro.Message);
    }

    private static JsonObject EtapaComTipo(bool admiteConferencia) => new()
    {
        ["tipoEtapa"] = new JsonObject
        {
            ["origemId"] = Guid.NewGuid().ToString(),
            ["codigo"] = "TIPO",
            ["nome"] = "Tipo",
            ["admitePontuacao"] = true,
            ["admiteEliminacao"] = false,
            ["notaDeOrigemNoEnem"] = false,
            ["exigeCorrecaoIndependente"] = false,
            ["admiteConferencia"] = admiteConferencia,
        },
    };

    private static JsonObject Documento(EtapaProcesso etapa)
    {
        JsonObject bruto = new() { ["etapas"] = ApoioDasIdentidadesDasBancasNoEnvelope.SerializarEtapas(Processo(etapa)) };
        return JsonNode.Parse(PerfilCanonicoV1.Instancia.Serializar(bruto))!.AsObject();
    }

    private static ProcessoSeletivo Processo(EtapaProcesso etapa)
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            "Processo de exemplo", TipoProcessoSnapshot.Criar(Guid.NewGuid(), "SELECAO", "Seleção").Value!,
            OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de seleção", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!,
            IdentificadorLegivel.Criar("processo-exemplo").Value);
        Result definido = processo.DefinirEtapas([EtapaQueCompoeANota(), etapa], new([]));
        definido.IsSuccess.Should().BeTrue(string.Join(";", definido.Errors.Select(e => e.Error.Code)));
        return processo;
    }

    private static EtapaProcesso EtapaQueCompoeANota()
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.Criar(Guid.NewGuid(), "PROVA", "Prova", true, true, false, false).Value!;
        return EtapaProcesso.Criar(
            ChaveLocal.Criar("etapa_prova").Value!,
            new IdentificacaoDaEtapa("Prova", CaraterEtapa.Classificatoria, tipo, 1, null),
            new DeclaracaoDaAvaliacaoDaEtapa(1m, null, 10m, null, FormaDeAvaliacao.Objetiva, null, null)).Value!;
    }

    private static EtapaProcesso EtapaDeConferencia()
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.CriarComCaracteristicas(
            Guid.NewGuid(), "CONFERENCIA", "Conferência", new(false, false, false, false, true)).Value!;
        return EtapaProcesso.Criar(
            ChaveLocal.Criar("etapa_conferencia").Value!,
            new IdentificacaoDaEtapa("Conferência", CaraterEtapa.Conferencia, tipo, 2, null),
            new DeclaracaoDaAvaliacaoDaEtapa(null, null, null, null, null, null, null)).Value!;
    }
}
