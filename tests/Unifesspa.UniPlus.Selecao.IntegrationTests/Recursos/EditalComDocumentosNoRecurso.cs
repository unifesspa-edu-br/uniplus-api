namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Grava no edital publicado os documentos de <see cref="DocumentosNoRecursoDoPsr"/>, para as rotas os lerem da versão gravada, como
/// leem os de um edital publicado pelo sistema. O documento repetido por pessoa da família fica de fora: este edital não tem
/// grupo por que repetir.
/// </summary>
internal static class EditalComDocumentosNoRecurso
{
    internal static byte[] Gravar(byte[] publicado)
    {
        ExigenciasDeclaradas declaradas = SemODocumentoPorPessoaDaFamilia();
        JsonObject edital = JsonNode.Parse(publicado)!.AsObject();
        GravarExigencias(edital, declaradas.DocumentosExigidos);
        ConfiguracaoPublicada original = new EnvelopeCodec()
            .Reidratar(RecursoContraAClassificacaoDoPsr.Edital(Guid.CreateVersion7(), publicado)).Value!.Configuracao;

        // As dependências saem antes do rascunho, que passa a ser o dono das fases lidas.
        edital["dependenciasEntreItens"] = DependenciasCom(original, declaradas.DocumentosExigidos);
        edital["regrasDeComprovacao"] = SerializacaoDasExigencias.SerializarRegrasDeComprovacao(
            RascunhoCom(original.Cronograma, declaradas.RegrasDeComprovacao));

        return PerfilCanonicoV1.Instancia.Serializar(edital);
    }

    private static ExigenciasDeclaradas SemODocumentoPorPessoaDaFamilia()
    {
        ExigenciasDeclaradas acrescentadas = DocumentosNoRecursoDoPsr.Acrescentar(new([], []));

        return new(
            [.. acrescentadas.DocumentosExigidos.Where(static documento => documento.Id != DocumentosNoRecursoDoPsr.PorPessoaDaFamilia)],
            [.. acrescentadas.RegrasDeComprovacao.Where(static regra => regra.DocumentoExigidoId != DocumentosNoRecursoDoPsr.PorPessoaDaFamilia)]);
    }

    private static void GravarExigencias(JsonObject edital, IReadOnlyList<DocumentoExigido> documentos)
    {
        JsonArray exigencias = SerializacaoDasExigencias.SerializarExigencias(documentos);

        // O edital do cenário é de uma versão do envelope anterior a esta chave, que o leitor dela recusa.
        foreach (JsonNode? exigencia in exigencias)
        {
            exigencia!.AsObject().Remove("exigenciaDeEnvioChave");
        }

        edital["documentosExigidos"]!["exigencias"] = exigencias;
    }

    // O leitor recalcula o grafo de dependências ao ler o edital e recusa o que não o reproduz; o documento é parte dele.
    private static JsonObject DependenciasCom(ConfiguracaoPublicada original, IReadOnlyList<DocumentoExigido> documentos) =>
        SerializacaoDosDados.SerializarGrafoDependencia(GrafoDependenciaConjunta.Construir(
            original.Coleta.Campos, original.DerivacoesEfetivas(), documentos, original.Coleta.Formularios,
            original.Coleta.TermosExigidos, original.Coleta.GruposColetados).Value!);

    // A escrita das regras é a da publicação, que as lê de um processo em rascunho.
    private static ProcessoSeletivo RascunhoCom(CronogramaDeclarado cronograma, IReadOnlyList<RegraDeComprovacao> regras)
    {
        ProcessoSeletivo processo = CenarioIdentidadeDasBancas.NovoProcesso("Documentos no recurso");
        processo.DefinirCronogramaFases(cronograma.CronogramaFases, [], cronograma.ConferenciasDasBancas).IsSuccess.Should().BeTrue();
        processo.DefinirDocumentosExigidos(regras).IsSuccess.Should().BeTrue();

        return processo;
    }
}
