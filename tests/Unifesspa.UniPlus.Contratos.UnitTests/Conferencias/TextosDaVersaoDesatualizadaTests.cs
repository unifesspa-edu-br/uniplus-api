namespace Unifesspa.UniPlus.Contratos.UnitTests.Conferencias;

using AwesomeAssertions;

using Unifesspa.UniPlus.Contratos.UnitTests.TestSupport.CodigosDeErro;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class TextosDaVersaoDesatualizadaTests
{
    [Theory]
    [InlineData("")]
    [InlineData(",,,")]
    [InlineData("*,\"outra\"")]
    [InlineData("sem-aspas")]
    public void Analisar_FormatoInvalido_ExplicaComoProsseguir(string valor)
    {
        Result<PrecondicaoIfMatch> resultado = IfMatchHeader.Analisar(valor);

        resultado.Error!.Code.Should().Be("Precondicao.Malformada");
        TextoSemTermosTecnicosDeTeste.Conferir(resultado.Error.Message, "Recarregue a página e tente de novo.");
    }

    [Theory]
    [InlineData("uniplus.selecao.documento_da_inscricao.etag_obrigatorio", "Falta a confirmação do envio do arquivo")]
    [InlineData("uniplus.selecao.inscricao.precondicao_falhou", "A inscrição foi alterada depois que você a abriu")]
    [InlineData("uniplus.selecao.inscricao.precondicao_requerida", "Não foi possível conferir se a inscrição está atualizada")]
    [InlineData("uniplus.selecao.precondicao_falhou", "O processo seletivo foi alterado depois que você o abriu")]
    [InlineData("uniplus.selecao.precondicao_malformada", "Não foi possível conferir qual versão você estava vendo")]
    [InlineData("uniplus.selecao.precondicao_requerida", "Não foi possível conferir se o processo seletivo está atualizado")]
    public void Catalogo_CodigoDaVersaoInformada_TituloClaro(string codigo, string titulo)
    {
        string caminho = Path.Join(AppContext.BaseDirectory, "contracts", "codigos-de-erro.json");
        DocumentoDoCatalogoDeErros catalogo = DocumentoDoCatalogoDeErros.Ler(File.ReadAllText(caminho));
        string recebido = catalogo.Codigos.Single(entrada => entrada.Codigo == codigo).Titulo;

        TextoSemTermosTecnicosDeTeste.Conferir(recebido, titulo);
    }
}
