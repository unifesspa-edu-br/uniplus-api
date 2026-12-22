namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao.PublicacaoDoDocumentoDeTeste;

/// <summary>
/// Cada campo que o documento completo escreve e o arquivo pode omitir é omitido e publicado. O valor que o sistema grava no lugar
/// tem de ser o padrão do esquema ou o herdado do cadastro: só assim o mesmo arquivo volta sem diferença. O campo que o documento
/// completo não escreve já está omitido nele.
/// </summary>
public sealed class CamposOpcionaisNoRegistroPublicadoTests
{
    // O arquivo do rascunho pode ainda não os ter, mas a publicação os cobra: nunca faltam no arquivo que criou uma versão.
    private static readonly string[] CobradosNaPublicacao =
    [
        "/coleta/opcoesDosDados/*/dadoCodigo",
        "/etapas/*/nome",
        "/etapas/*/escalaDeAtendimento/*/fracao",
        "/etapas/*/escalaDeAtendimento/*/rotulo",
        "/provaPresencial",
    ];

    private static readonly HashSet<string> PendenciasDoCompleto = [.. PendenciasParaPublicar(Completo())];

    [Fact]
    public void Comparar_ArquivoSemUmCampoOpcionalContraAPropriaVersao_NaoApontaDiferenca()
    {
        (string Campo, JsonObject Documento)[] omissoes =
            [.. PontosDoDocumento.Propriedades(Forma).Except(CobradosNaPublicacao).SelectMany(static campo => SemOCampo(campo).Select(documento => (campo, documento)))];

        omissoes.SelectMany(static omissao => DiferencasContraAPropriaVersao(omissao.Documento).Select(diferenca => $"{omissao.Campo} -> {diferenca}"))
            .Should().BeEmpty();
        omissoes.Select(static omissao => omissao.Campo).Should().Contain(
            ["/etapas/*/bancas/*/regraDeDeliberacao/suplentes", "/formularios/*/itens/*/pedirConfirmacao", "/documentosExigidos/exigencias/*/formatosPermitidos",
             "/documentosExigidos/exigencias/*/tamanhoMaximoBytes", "/cronograma/fases/*/regraRecurso/guardaDaVaga", "/divulgacao"]);
    }

    // O documento sem o campo, no primeiro lugar em que a omissão é aceita e não impede a publicação; nenhum, quando o campo é sempre cobrado.
    private static IEnumerable<JsonObject> SemOCampo(string campo) =>
        PontosDoDocumento.Em(Completo(), campo).Select(Sem)
            .Where(static documento => !RecusasDoEsquema(documento).Any() && Recusas(documento).Count == 0 && PendenciasDoCompleto.IsSupersetOf(PendenciasParaPublicar(documento)))
            .Take(1);

    private static JsonObject Sem(string ponteiro)
    {
        JsonObject documento = Completo();
        int fim = ponteiro.LastIndexOf('/');
        PonteiroJson.Resolver(documento, ponteiro[..fim])!.AsObject().Remove(ponteiro[(fim + 1)..]);
        return documento;
    }
}
