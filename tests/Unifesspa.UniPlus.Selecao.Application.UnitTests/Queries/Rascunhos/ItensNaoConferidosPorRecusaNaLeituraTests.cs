namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos.JulgamentoDoRascunhoDeTeste;

public sealed class ItensNaoConferidosPorRecusaNaLeituraTests
{
    private const string Documento = "exigencia_sem_regra_de_documento";
    private const string BaseLegal = "exigencias_base_legal_nao_resolvida";
    private const string Repeticao = "exigencia_repete_por_grupo_do_formulario";
    private const string Sufixo = "(não conferido por inteiro: a leitura recusou documento exigido ou regra de documento; corrija o que foi recusado para que este item possa ser conferido)";
    private const string Recusada = """{ "forma": "DOCUMENTO", "exigenciaChave": "inexistente" }""";
    private const string Aceita = """{ "forma": "DOCUMENTO", "exigenciaChave": "comprovante" }""";
    private readonly JulgamentoDoRascunhoDeTeste _julgador = new();

    [Theory]
    [InlineData(Documento)]
    [InlineData(BaseLegal)]
    [InlineData(Repeticao)]
    public async Task RegraRecusada_ItemNaoConferido(string codigo)
    {
        ResultadoDoJulgamento julgamento = await JulgarAsync(Recusada);
        VerificarNaoConferido(julgamento, codigo);
    }

    [Fact]
    public async Task RegraRecusadaEBaseLegalAusente_PainelNaoConferidoEConferenciaRecusaBaseLegal()
    {
        ResultadoDoJulgamento julgamento = await JulgarAsync($"{Recusada}, {Aceita}");
        VerificarNaoConferido(julgamento, BaseLegal);
        julgamento.Conferencia.Errors.Should().Contain(c => c.Field == "/documentosExigidos/exigencias/0" && c.Error.Message.Contains("base legal", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RegraRecusadaEGrupoInexistente_PainelNaoConferidoEConferenciaRecusaRepeticao()
    {
        const string repetida = """{ "forma": "DOCUMENTO", "exigenciaChave": "comprovante", "grupoDoFormularioParaRepeticao": "FAMILIA" }""";
        ResultadoDoJulgamento julgamento = await JulgarAsync($"{Recusada}, {repetida}");
        VerificarNaoConferido(julgamento, Repeticao);
        julgamento.Conferencia.Errors.Should().Contain(c => c.Field == "/documentosExigidos/regrasDeComprovacao/1/grupoDoFormularioParaRepeticao");
    }

    [Theory]
    [InlineData(Documento, "Documentos exigidos citados por uma regra de documento")]
    [InlineData(BaseLegal, "Base legal das exigências documentais")]
    [InlineData(Repeticao, "Exigência documental: repete por grupo dos formulários, conhecido até a fase da exigência")]
    public async Task RegrasLidasSemPendencia_ItemAtendidoComRotulo(string codigo, string rotulo)
    {
        ResultadoDoJulgamento julgamento = await JulgarAsync(Aceita, comBaseLegal: true);
        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().BeEmpty();
        ItemConformidadeDto item = julgamento.Painel.Itens.Should().ContainSingle(i => i.Codigo == codigo).Subject;
        item.Ok.Should().BeTrue();
        item.Dimensao.Should().Be(DimensaoConformidade.ExigenciasDocumentais);
        item.Mensagem.Should().Be(rotulo);
    }

    [Theory]
    [InlineData(Documento)]
    [InlineData(BaseLegal)]
    [InlineData(Repeticao)]
    public async Task DocumentoRecusado_ItemPendenteSemRecusaNasRegras(string codigo)
    {
        ResultadoDoJulgamento julgamento = await JulgarComDocumentoRecusadoAsync(Aceita);
        VerificarNaoConferido(julgamento, codigo);
        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().Contain(parte => parte.Causa.Field == "/documentosExigidos/exigencias/1/tipoDocumentoCodigo");
        julgamento.Conferencia.Errors.Should().NotContain(c => c.Field != null && c.Field.Contains("regrasDeComprovacao", StringComparison.Ordinal));
    }

    [Fact]
    public async Task DocumentoRecusadoEOutroSemRegra_ItemListaDocumentoENaoConferido()
    {
        ResultadoDoJulgamento julgamento = await JulgarComDocumentoRecusadoAsync(string.Empty);
        VerificarNaoConferido(julgamento, Documento);
        julgamento.Painel.Itens.Should().ContainSingle(i => i.Codigo == Documento).Subject.Mensagem
            .Should().Contain("COMPROVANTE — Comprovante fictício").And.EndWith(Sufixo);
        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().Contain(parte => parte.Causa.Field == "/documentosExigidos/exigencias/1/tipoDocumentoCodigo");
    }

    private async Task<ResultadoDoJulgamento> JulgarComDocumentoRecusadoAsync(string regras)
    {
        _julgador.ConfigurarTipoDeDocumento();
        string segundo = Exigencia.Replace("\"comprovante\"", "\"segundo\"", StringComparison.Ordinal)
            .Replace("\"COMPROVANTE\"", "\"INEXISTENTE\"", StringComparison.Ordinal);
        string comBase = Exigencia.Replace("\"obrigatorio\": true", "\"obrigatorio\": true, \"basesLegais\": [{ \"referencia\": \"Edital\", \"abrangencia\": \"INTERNA_EDITAL\", \"situacao\": \"RESOLVIDO\" }]", StringComparison.Ordinal);
        string blocos = ComDuasExigencias(Blocos(true, regras)).Replace(Exigencia, comBase, StringComparison.Ordinal);
        blocos = blocos.Replace(Exigencia.Replace("\"comprovante\"", "\"segundo\"", StringComparison.Ordinal), segundo, StringComparison.Ordinal);
        return await _julgador.JulgarODocumentoAsync(DocumentoCom(Identificacao(), blocos));
    }

    private static void VerificarNaoConferido(ResultadoDoJulgamento julgamento, string codigo)
    {
        julgamento.Origem.PosicoesNoDocumento.PartesRecusadas.Should().NotBeEmpty();
        ItemConformidadeDto item = julgamento.Painel.Itens.Should().ContainSingle(i => i.Codigo == codigo).Subject;
        item.Ok.Should().BeFalse();
        item.Dimensao.Should().Be(DimensaoConformidade.ExigenciasDocumentais);
        item.Mensagem.Should().EndWith(Sufixo);
    }

    private async Task<ResultadoDoJulgamento> JulgarAsync(string regras, bool comBaseLegal = false)
    {
        _julgador.ConfigurarTipoDeDocumento();
        string blocos = Blocos(true, regras);
        if (comBaseLegal)
        {
            blocos = blocos.Replace("\"obrigatorio\": true }], \"regrasDeComprovacao\"", "\"obrigatorio\": true, \"basesLegais\": [{ \"referencia\": \"Edital\", \"abrangencia\": \"INTERNA_EDITAL\", \"situacao\": \"RESOLVIDO\" }] }], \"regrasDeComprovacao\"", StringComparison.Ordinal);
        }
        return await _julgador.JulgarODocumentoAsync(DocumentoCom(Identificacao(), blocos));
    }
}
