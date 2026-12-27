namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class DocumentoDoResultadoNoModeloTests
{
    private const string Documentos = "documentos_do_resultado";
    private const string Arquivos = "arquivos_do_resultado";
    private const string Assinantes = "assinantes_do_resultado";

    [Fact(DisplayName = "Na origem de um cálculo, só há um documento em geração ou pronto por processo, item e ciclo")]
    public void Documento_ListaDoCalculo_TemIndiceUnicoParcial() =>
        ModeloDaSelecao.Indice(Documentos, "ux_documentos_do_resultado_calculo_vigente").Should().BeEquivalentTo(new IndiceDoModelo(
            true, "calculo_id IS NOT NULL AND situacao IN ('EM_GERACAO', 'PRONTO')", ["processo_seletivo_id", "item_do_edital", "ciclo_do_item"]));

    [Fact(DisplayName = "Na origem de uma chamada, só há um documento em geração ou pronto por chamada, item e ciclo")]
    public void Documento_ListaDaChamada_TemIndiceUnicoParcial() =>
        ModeloDaSelecao.Indice(Documentos, "ux_documentos_do_resultado_chamada_vigente").Should().BeEquivalentTo(new IndiceDoModelo(
            true, "chamada_id IS NOT NULL AND situacao IN ('EM_GERACAO', 'PRONTO')", ["chamada_id", "item_do_edital", "ciclo_do_item"]));

    [Fact(DisplayName = "Cada parte de um anexo e cada arquivo gravado aparecem uma vez só")]
    public void Arquivo_ParteEDocumento_TemIndicesUnicos()
    {
        ModeloDaSelecao.Indice(Arquivos, "ux_arquivos_do_resultado_documento_anexo_formato_parte")
            .Should().BeEquivalentTo(new IndiceDoModelo(true, null, ["documento_do_resultado_id", "anexo", "formato", "parte"]));
        ModeloDaSelecao.Indice(Arquivos, "ux_arquivos_do_resultado_documento_a_publicar")
            .Should().BeEquivalentTo(new IndiceDoModelo(true, null, ["documento_a_publicar_id"]));
    }

    [Theory(DisplayName = "As restrições do documento usam os códigos publicados")]
    [InlineData("ck_documentos_do_resultado_situacao", "situacao IN ('EM_GERACAO', 'PRONTO', 'FALHOU', 'DESCARTADO', 'SUBSTITUIDO')")]
    [InlineData("ck_documentos_do_resultado_falha", "falha IN ('SERVICO_INDISPONIVEL', 'TEMPO_ESGOTADO', 'ARQUIVO_NAO_GERADO')")]
    [InlineData("ck_documentos_do_resultado_falha_da_situacao", "(falha IS NOT NULL) = (situacao = 'FALHOU')")]
    [InlineData("ck_documentos_do_resultado_gerado_em", "(gerado_em IS NOT NULL) = (situacao IN ('PRONTO', 'SUBSTITUIDO'))")]
    [InlineData("ck_documentos_do_resultado_prazo", "prazo_ate > pedido_em")]
    [InlineData("ck_documentos_do_resultado_origem", "num_nonnulls(calculo_id, chamada_id) = 1")]
    [InlineData("ck_documentos_do_resultado_ciclo", "ciclo_do_item >= 1")]
    [InlineData("ck_documentos_do_resultado_versao_do_modelo", "versao_do_modelo >= 1")]
    public void Documento_Restricoes_UsamOsCodigosPublicados(string restricao, string sql) =>
        ModeloDaSelecao.SqlDaRestricao(typeof(DocumentoDoResultado), restricao).Should().Be(sql);

    [Fact(DisplayName = "Cada posição da lista de assinantes aparece uma vez só no documento")]
    public void Assinante_Posicao_TemIndiceUnico() =>
        ModeloDaSelecao.Indice(Assinantes, "ux_assinantes_do_resultado_documento_posicao")
            .Should().BeEquivalentTo(new IndiceDoModelo(true, null, ["documento_do_resultado_id", "posicao"]));

    [Theory(DisplayName = "Cada posição tem a conta e o nome de quem assina ou, sozinha, a causa de quem ficou de fora")]
    [InlineData("ck_assinantes_do_resultado_posicao", "posicao >= 1")]
    [InlineData("ck_assinantes_do_resultado_causa", "causa IN ('REPETIDO', 'NAO_CADASTRADO', 'INATIVO', 'SEM_ACEITE_VIGENTE', 'SEM_AUTORIDADE')")]
    [InlineData("ck_assinantes_do_resultado_pessoa_ou_causa",
        "(codigo_da_conta IS NOT NULL) = (causa IS NULL) AND (nome IS NOT NULL) = (causa IS NULL)")]
    public void Assinante_Restricoes_SeparamQuemAssinaDeQuemFicouDeFora(string restricao, string sql) =>
        ModeloDaSelecao.SqlDaRestricao(typeof(AssinanteDoResultado), restricao).Should().Be(sql);

    [Fact(DisplayName = "A finalidade gerada pelo sistema é aceita pelo banco e cabe na coluna")]
    public void Finalidade_AnexoDoResultado_CabeNaColuna()
    {
        ModeloDaSelecao.SqlDaRestricao(typeof(DocumentoAPublicar), "ck_documentos_a_publicar_finalidade").Should()
            .Be("finalidade IN ('DOCUMENTO_DO_EDITAL', 'ANEXO_DO_EDITAL', 'DOCUMENTO_DE_ATO', 'ANEXO_DO_RESULTADO', 'LISTA_ASSINADA')");
        ModeloDaSelecao.Propriedade(typeof(DocumentoAPublicar), nameof(DocumentoAPublicar.Finalidade)).GetMaxLength()
            .Should().BeGreaterThanOrEqualTo("ANEXO_DO_RESULTADO".Length);
    }

    [Fact(DisplayName = "A planilha ODS só cabe no arquivo gerado pelo sistema, e o anexo da habilitação cabe na coluna")]
    public void Formato_Planilha_SoNoAnexoDoResultado()
    {
        ModeloDaSelecao.SqlDaRestricao(typeof(DocumentoAPublicar), "ck_documentos_a_publicar_planilha_gerada")
            .Should().Be("formato <> 'ODS' OR finalidade = 'ANEXO_DO_RESULTADO'");
        ModeloDaSelecao.SqlDaRestricao(typeof(ArquivoDoResultado), "ck_arquivos_do_resultado_formato").Should().Be("formato IN ('ODS', 'PDF')");
        ModeloDaSelecao.Propriedade(typeof(ArquivoDoResultado), nameof(ArquivoDoResultado.Anexo)).GetMaxLength()
            .Should().BeGreaterThanOrEqualTo("RESULTADO_DA_HABILITACAO".Length);
    }

    [Fact(DisplayName = "O documento aponta para o cálculo do mesmo processo, item e ciclo, e nenhum vínculo apaga junto")]
    public void Vinculos_ApontamParaOMesmoItem_SemApagarJunto()
    {
        IForeignKey[] vinculos = [.. ModeloDaSelecao.Entidade(typeof(DocumentoDoResultado)).GetForeignKeys(),
            .. ModeloDaSelecao.Entidade(typeof(ArquivoDoResultado)).GetForeignKeys(),
            .. ModeloDaSelecao.Entidade(typeof(AssinanteDoResultado)).GetForeignKeys()];

        vinculos.Should().HaveCount(6).And.OnlyContain(static vinculo => vinculo.DeleteBehavior == DeleteBehavior.Restrict);
        vinculos.Single(static vinculo => vinculo.PrincipalEntityType.ClrType == typeof(CalculoDaClassificacao))
            .PrincipalKey.GetName().Should().Be("uq_calculos_da_classificacao_id_processo_item_ciclo");
    }

    [Fact(DisplayName = "As inscrições do arquivo ficam numa lista de identificadores, obrigatória")]
    public void Arquivo_Inscricoes_ListaDeIdentificadores()
    {
        IProperty inscricoes = ModeloDaSelecao.Propriedade(typeof(ArquivoDoResultado), nameof(ArquivoDoResultado.InscricaoIds));

        (inscricoes.GetColumnType(), inscricoes.IsNullable).Should().Be(("uuid[]", false));
    }
}
