namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ExigenciasSemRegraDeDocumento
{
    internal const string CodigoDoItem = "exigencia_sem_regra_de_documento";
    internal static string OrientacaoDaConsequencia => $"declare também na exigência a consequência «{ConsequenciaDoDescumprimento.SemEfeitoNoResultado.Rotulo()}»";

    internal sealed record DocumentoSemRegra(int Posicao, string Descricao, bool Opcional);

    // Com regra de documento recusada na leitura não há como dizer quais documentos ficaram sem regra. Regra ou grupo cortado
    // por documento recusado não deixa recusa própria: as chaves enviadas cobrem os documentos que ele citava.
    internal static IReadOnlyList<DocumentoSemRegra> Avaliar(ConfiguracaoDeclarada configuracao)
    {
        if (!PartesRecusadasDasExigencias.RegrasLidasPorInteiro(configuracao))
        {
            return [];
        }

        IReadOnlyList<DocumentoExigido> pendentes = [.. configuracao.Exigencias.DocumentosSemRegraDeDocumento()
            .Where(documento => !configuracao.Origem.AlgumaRegraEnviadaCita(documento.Chave.Valor))];
        return [.. configuracao.Exigencias.DocumentosExigidos.Select(static (documento, posicao) => (documento, posicao))
            .Where(item => pendentes.Contains(item.documento))
            .Select(item => new DocumentoSemRegra(item.posicao, DescreverDocumento(item.documento, pendentes), !item.documento.Obrigatorio))];
    }

    internal static IReadOnlyList<FieldError> Recusas(ConfiguracaoDeclarada configuracao) =>
        [.. Avaliar(configuracao).Select(static documento => new FieldError(
            CaminhosDasExigencias.DaExigencia(documento.Posicao),
            new DomainError(ProcessoSeletivoErrorCodes.ConformidadeInsuficiente, MensagemDaRecusa(documento)), Origem: CodigoDoItem))];

    private static string MensagemDaRecusa(DocumentoSemRegra documento) =>
        $"O documento exigido {documento.Descricao} não é citado por nenhuma regra de documento. Inclua uma regra de documento que o cite, sozinha ou como item de um grupo."
        + (documento.Opcional ? $" Como o documento é opcional, {OrientacaoDaConsequencia}." : string.Empty);

    private static string DescreverDocumento(DocumentoExigido documento, IReadOnlyList<DocumentoExigido> pendentes)
    {
        bool repetido = pendentes.Count(outro => outro.TipoDocumentoOrigemId == documento.TipoDocumentoOrigemId) > 1;
        string chave = CaracteresInvisiveis.ParaEco(documento.Chave.Valor, TextoCongelado.TamanhoMaximoEcoado);
        return $"{TextoCodigoENome.DescreverCodigoENome(documento.TipoDocumentoCodigo, documento.TipoDocumentoNome)}{(repetido ? $" ({chave})" : string.Empty)}";
    }
}
