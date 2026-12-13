namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class VinculosDaPreAnaliseNoEnvelopeTests
{
    private static readonly string[] ChavesDaEtapa = ["faseProdutoraChave", "etapaProdutoraChave", "etapaDePreAnaliseChave"];

    [Fact]
    public void Etapa_ComVinculos_FazIdaEVoltaPeloEnvelope()
    {
        JsonObject documento = Documento(EtapaDeConferencia(new("fase_habilitacao", null, "outra")));
        LeitorEnvelope leitor = new();

        EtapaProcesso lida = LeituraDasEtapas.LerEtapas(leitor, documento).Single(e => e.Carater == CaraterEtapa.Conferencia);

        leitor.Falhou.Should().BeFalse();
        lida.Vinculos.Should().Be(new VinculosDaPreAnalise("fase_habilitacao", null, "outra"));
    }

    [Fact]
    public void Escritor_SemVinculos_GravaAsTresChavesComNullExplicito()
    {
        JsonObject etapa = Documento(EtapaDeConferencia(VinculosDaPreAnalise.Nenhum))["etapas"]![1]!.AsObject();

        foreach (string chave in ChavesDaEtapa)
        {
            etapa.ContainsKey(chave).Should().BeTrue(chave);
            etapa[chave].Should().BeNull(chave);
        }
    }

    [Fact]
    public void Versao0060_SemVinculosGravados_LeComoSemVinculos()
    {
        JsonObject documento = Documento(EtapaDeConferencia(VinculosDaPreAnalise.Nenhum));
        LeitorEnvelope leitor = new();

        EtapaProcesso lida = LeituraDasEtapas.LerEtapas(leitor, documento).Single(e => e.Carater == CaraterEtapa.Conferencia);

        leitor.Falhou.Should().BeFalse();
        lida.Vinculos.Declara.Should().BeFalse();
    }

    [Theory]
    [InlineData("faseProdutoraChave")]
    [InlineData("etapaProdutoraChave")]
    [InlineData("etapaDePreAnaliseChave")]
    public void Versao0060_EtapaSemUmaDasChaves_EhEnvelopeMalformado(string chave)
    {
        JsonObject documento = Documento(EtapaDeConferencia(VinculosDaPreAnalise.Nenhum));
        documento["etapas"]![1]!.AsObject().Remove(chave);
        LeitorEnvelope leitor = new();

        LeituraDasEtapas.LerEtapas(leitor, documento);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(chave).And.Contain("está ausente");
    }

    [Theory]
    [InlineData("faseProdutoraChave")]
    [InlineData("etapaProdutoraChave")]
    [InlineData("etapaDePreAnaliseChave")]
    public void Versao0059_EtapaComUmaDasChaves_EhEnvelopeMalformado(string chave)
    {
        JsonObject documento = Documento(EtapaDeConferencia(VinculosDaPreAnalise.Nenhum));
        SemOsVinculosEOTipoNovo(documento);
        documento["etapas"]![1]![chave] = "qualquer_chave";
        LeitorEnvelope leitor = new("0.0.59");

        LeituraDasEtapas.LerEtapas(leitor, documento);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain(chave).And.Contain("não pertence a esta versão");
    }

    [Fact]
    public void Versao0059_EtapaSemAsChaves_LeComoSemVinculos()
    {
        JsonObject documento = Documento(EtapaDeConferencia(VinculosDaPreAnalise.Nenhum));
        documento["etapas"]!.AsArray().RemoveAt(1);
        SemOsVinculosEOTipoNovo(documento);
        LeitorEnvelope leitor = new("0.0.59");

        IReadOnlyList<EtapaProcesso> lidas = LeituraDasEtapas.LerEtapas(leitor, documento);

        leitor.Falhou.Should().BeFalse(leitor.Falhou ? leitor.Erro.Message : null);
        lidas.Should().OnlyContain(e => !e.Vinculos.Declara);
    }

    [Fact]
    public void Versao0060_ChaveMaiorQueOLimiteDaChaveLocal_EhEnvelopeMalformado()
    {
        JsonObject documento = Documento(EtapaDeConferencia(VinculosDaPreAnalise.Nenhum));
        documento["etapas"]![1]!["etapaDePreAnaliseChave"] = new string('a', ChaveLocal.ComprimentoMaximo + 1);
        LeitorEnvelope leitor = new();

        LeituraDasEtapas.LerEtapas(leitor, documento);

        leitor.Falhou.Should().BeTrue();
    }

    [Fact]
    public void Formulario_ComEtapaProdutora_FazIdaEVoltaPeloEnvelope()
    {
        JsonObject formulario = FormularioComTermosNoEnvelope.Formulario("INSCRICAO");
        formulario["etapaProdutoraChave"] = "producao";
        LeitorEnvelope leitor = new();

        (IReadOnlyList<FormularioProcesso> formularios, _) = LeituraDosFormularios.LerFormularios(
            leitor, FormularioComTermosNoEnvelope.Documento(formulario), FormulariosDoDocumentoDeTeste.SemFases);

        leitor.Falhou.Should().BeFalse(leitor.Falhou ? leitor.Erro.Message : null);
        formularios.Single().EtapaProdutoraChave.Should().Be("producao");
    }

    [Fact]
    public void Formulario_Versao0060_SemAChave_EhEnvelopeMalformado()
    {
        JsonObject formulario = FormularioComTermosNoEnvelope.Formulario("INSCRICAO");
        formulario.Remove("etapaProdutoraChave");
        LeitorEnvelope leitor = new();

        LeituraDosFormularios.LerFormularios(leitor, FormularioComTermosNoEnvelope.Documento(formulario), FormulariosDoDocumentoDeTeste.SemFases);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("etapaProdutoraChave").And.Contain("está ausente");
    }

    [Fact]
    public void Formulario_Versao0059_ComAChave_EhEnvelopeMalformado()
    {
        JsonObject formulario = FormularioComTermosNoEnvelope.Formulario("INSCRICAO");
        formulario["etapaProdutoraChave"] = "producao";
        LeitorEnvelope leitor = new("0.0.59");

        LeituraDosFormularios.LerFormularios(leitor, FormularioComTermosNoEnvelope.Documento(formulario), FormulariosDoDocumentoDeTeste.SemFases);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("etapaProdutoraChave").And.Contain("não pertence a esta versão");
    }

    private static void SemOsVinculosEOTipoNovo(JsonObject documento)
    {
        foreach (JsonObject etapa in documento["etapas"]!.AsArray().OfType<JsonObject>())
        {
            etapa["tipoEtapa"]!.AsObject().Remove("admiteConferencia");
            foreach (string chave in ChavesDaEtapa)
            {
                etapa.Remove(chave);
            }
        }
    }

    private static JsonObject Documento(EtapaProcesso etapa)
    {
        JsonObject bruto = new() { ["etapas"] = SerializacaoDasEtapas.SerializarEtapas(Processo(etapa)) };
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
        Result definido = processo.DefinirEtapas([EtapaQueCompoeANota(), etapa]);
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

    private static EtapaProcesso EtapaDeConferencia(VinculosDaPreAnalise vinculos)
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.CriarComCaracteristicas(
            Guid.NewGuid(), "CONFERENCIA", "Conferência", new(false, false, false, false, true)).Value!;
        return EtapaProcesso.Criar(
            ChaveLocal.Criar("etapa_conferencia").Value!,
            new IdentificacaoDaEtapa("Conferência", CaraterEtapa.Conferencia, tipo, 2, null, vinculos),
            new DeclaracaoDaAvaliacaoDaEtapa(null, null, null, null, null, null, null)).Value!;
    }
}
