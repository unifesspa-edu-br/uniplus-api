namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos.JulgamentoDoRascunhoDeTeste;

public sealed class CoberturaDasExigenciasNoPainelTests
{
    private const string Codigo = "exigencia_sem_regra_de_documento";
    private const string Exigencia = """{ "chave": "comprovante", "tipoDocumentoCodigo": "COMPROVANTE", "faseChave": "inscricao", "formularioCodigo": "INSCRICAO", "aplicabilidade": "GERAL", "formatosPermitidos": { "qualquer": true }, "obrigatorio": true }""";
    private readonly JulgamentoDoRascunhoDeTeste _julgador = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DocumentoSemRegra_ImpedePublicacaoMesmoQuandoOpcional(bool obrigatorio)
    {
        ResultadoDoJulgamento julgamento = await JulgarAsync(obrigatorio, false);
        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().BeEmpty();
        julgamento.ProcessoDoPainel.Declaracao().Exigencias.DocumentosExigidos.Should().ContainSingle();
        ItemConformidadeDto item = julgamento.Painel.Itens.Should().ContainSingle(i => i.Codigo == Codigo).Subject;
        item.Ok.Should().BeFalse();
        item.Dimensao.Should().Be(DimensaoConformidade.ExigenciasDocumentais);
        item.Mensagem.Should().Contain("COMPROVANTE — Comprovante fictício").And.NotContain("(comprovante)");
        FieldError recusa = julgamento.Conferencia.Errors.Should().ContainSingle(c => c.Error.Code == "ProcessoSeletivo.ConformidadeInsuficiente" && c.Origem == Codigo).Subject;
        recusa.Field.Should().Be("/documentosExigidos/exigencias/0");
        recusa.Error.Message.Should().Contain("COMPROVANTE — Comprovante fictício").And.Contain("não é citado por nenhuma regra de documento");
        item.Mensagem.Contains("Sem efeito no resultado", StringComparison.Ordinal).Should().Be(!obrigatorio);
        recusa.Error.Message.Contains("Sem efeito no resultado", StringComparison.Ordinal).Should().Be(!obrigatorio);
    }

    [Fact]
    public async Task DocumentosSemRegra_TipoRepetidoIdentificaCadaChave()
    {
        _julgador.ConfigurarTipoDeDocumento();
        string primeiro = Exigencia.Replace("\"comprovante\"", "\"primeiro\"", StringComparison.Ordinal);
        string segundo = Exigencia.Replace("\"comprovante\"", "\"segundo\"", StringComparison.Ordinal);
        string blocos = Blocos(true, string.Empty).Replace(Exigencia, $"{primeiro}, {segundo}", StringComparison.Ordinal);
        ResultadoDoJulgamento julgamento = await _julgador.JulgarODocumentoAsync(DocumentoCom(Identificacao(), blocos));
        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().BeEmpty();
        julgamento.ProcessoDoPainel.Declaracao().Exigencias.DocumentosExigidos.Should().HaveCount(2);
        julgamento.Painel.Itens.Should().ContainSingle(item => item.Codigo == Codigo).Subject.Mensagem
            .Should().Contain("COMPROVANTE — Comprovante fictício (primeiro); COMPROVANTE — Comprovante fictício (segundo)");
        FieldError[] recusas = julgamento.Conferencia.Errors.Where(causa => causa.Origem == Codigo).ToArray();
        recusas.Select(causa => causa.Field).Should().Equal("/documentosExigidos/exigencias/0", "/documentosExigidos/exigencias/1");
        recusas[0].Error.Message.Should().Contain("COMPROVANTE — Comprovante fictício (primeiro)");
        recusas[1].Error.Message.Should().Contain("COMPROVANTE — Comprovante fictício (segundo)");
    }

    [Fact]
    public async Task DocumentoCitadoEmGrupo_PermiteConformidadeDocumental()
    {
        ResultadoDoJulgamento julgamento = await JulgarAsync(true, true);
        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().BeEmpty();
        julgamento.ProcessoDoPainel.Declaracao().Exigencias.DocumentosExigidos.Should().ContainSingle();
        julgamento.ProcessoDoPainel.Declaracao().Exigencias.RegrasDeComprovacao.Should().Contain(r => r.Itens.Count == 1 && r.Itens[0].DocumentoExigidoId != null);
        julgamento.Painel.Itens.Should().ContainSingle(i => i.Codigo == Codigo && i.Ok && i.Dimensao == DimensaoConformidade.ExigenciasDocumentais);
        julgamento.Conferencia.Errors.Should().NotContain(c => c.Origem == Codigo);
    }

    [Fact]
    public async Task ListaDeRegrasRecusada_ItemPendenteNaoConferido()
    {
        _julgador.ConfigurarTipoDeDocumento();
        ResultadoDoJulgamento julgamento = await _julgador.JulgarODocumentoAsync(DocumentoCom(Identificacao(), Blocos(true, """{ "forma": "DOCUMENTO", "exigenciaChave": "inexistente" }""")));
        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().NotBeEmpty();
        julgamento.Conferencia.Errors.Should().NotContain(causa => causa.Origem == Codigo);
        julgamento.Conferencia.Errors.Should().Contain(causa => causa.Field != null && causa.Field.Contains("regrasDeComprovacao", StringComparison.Ordinal));
    }

    [Fact]
    public async Task DocumentoSemRegraEOutraPendencia_ApresentaAmbasAsCausas()
    {
        ResultadoDoJulgamento julgamento = await JulgarAsync(true, false);
        julgamento.Conferencia.Errors.Where(causa => causa.Origem == Codigo || causa.Field == "/documentosExigidos/exigencias/0" && causa.Error.Code == ProcessoSeletivoErrorCodes.ConformidadeInsuficiente)
            .Select(causa => (causa.Field, causa.Origem)).Should().Equal(("/documentosExigidos/exigencias/0", Codigo), ("/documentosExigidos/exigencias/0", null));
    }

    [Fact]
    public async Task UmDocumentoCitado_OutroSemRegra_RecusaSomenteOPendente()
    {
        _julgador.ConfigurarTipoDeDocumento();
        string blocos = ComDuasExigencias(Blocos(true, """{ "forma": "DOCUMENTO", "exigenciaChave": "comprovante" }"""));
        ResultadoDoJulgamento julgamento = await _julgador.JulgarODocumentoAsync(DocumentoCom(Identificacao(), blocos));
        julgamento.Conferencia.Errors.Should().ContainSingle(causa => causa.Origem == Codigo).Subject.Field
            .Should().Be("/documentosExigidos/exigencias/1");
    }

    [Fact]
    public async Task ExigenciaAnteriorRecusada_RecusaUsaPosicaoEnviada()
    {
        _julgador.ConfigurarTipoDeDocumento();
        string blocos = ComDuasExigencias(Blocos(true, string.Empty)).Replace("\"chave\": \"comprovante\"", "\"chave\": \"\"", StringComparison.Ordinal);
        ResultadoDoJulgamento julgamento = await _julgador.JulgarODocumentoAsync(DocumentoCom(Identificacao(), blocos));
        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().NotBeEmpty();
        julgamento.Conferencia.Errors.Should().ContainSingle(causa => causa.Origem == Codigo).Subject.Field
            .Should().Be("/documentosExigidos/exigencias/1");
    }

    private static string ComDuasExigencias(string blocos)
    {
        string segundo = Exigencia.Replace("\"comprovante\"", "\"segundo\"", StringComparison.Ordinal);
        return blocos.Replace(Exigencia, $"{Exigencia}, {segundo}", StringComparison.Ordinal);
    }

    private async Task<ResultadoDoJulgamento> JulgarAsync(bool obrigatorio, bool comRegra)
    {
        _julgador.ConfigurarTipoDeDocumento();
        string regra = comRegra ? """{ "forma": "QUANTIDADE_MINIMA_DE_ITENS", "quantidadeMinima": 1, "itens": [{ "forma": "DOCUMENTO", "exigenciaChave": "comprovante" }] }""" : string.Empty;
        return await _julgador.JulgarODocumentoAsync(DocumentoCom(Identificacao(), Blocos(obrigatorio, regra)));
    }
}
