namespace Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As causas do documento que não impedem o salvamento: as partes que a leitura do documento recusou, pelas mesmas regras de domínio
/// da gravação por dimensão e da publicação, o motivo de decisão que o cadastro desativou, a prova presencial conferida no Geo e as
/// citações de modelos que não se resolvem. Cada causa aponta o ponto do documento, e as causas saem na ordem única do diagnóstico.
/// O documento é lido inteiro antes de gravar, para a espera pelo Geo não ficar presa à trava da linha do rascunho; o diagnóstico é a
/// previsão do que a publicação encontra, porque ela lê os cadastros de novo.
/// </summary>
public sealed class DiagnosticoDoRascunho(
    LeituraDaConfiguracaoDoDocumento leitura,
    ConferenciaDaProvaPresencialDoDocumento provaPresencial,
    ResolucaoDosModelosCitados modelos)
{
    /// <summary>Lê o documento inteiro uma vez e confere nele o que depende do Geo, sem tocar no rascunho.</summary>
    public async Task<Result<DocumentoConferidoAntesDeGravar>> ConferirAntesDeGravarAsync(DocumentoDoRascunho documento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documento);

        Result<ConfiguracaoLida> lida = await leitura
            .LerAsync(JsonNode.Parse(documento.Conteudo)!.AsObject(), VersaoConfiguracao.NumeroDaAbertura, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure)
        {
            return Result<DocumentoConferidoAntesDeGravar>.Failure(lida.Error!);
        }

        ProvaPresencialConferida conferida = await provaPresencial.ConferirAsync(lida.Value!.ProvaPresencial, cancellationToken).ConfigureAwait(false);

        return Result<DocumentoConferidoAntesDeGravar>.Success(new DocumentoConferidoAntesDeGravar(lida.Value, conferida));
    }

    /// <summary>As causas do rascunho gravado: as partes recusadas na leitura, o motivo desativado, a prova presencial conferida e os modelos.</summary>
    public async Task<IReadOnlyList<FieldError>> DiagnosticarAsync(
        RascunhoDeProcessoSeletivo rascunho, DocumentoConferidoAntesDeGravar conferido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rascunho);
        ArgumentNullException.ThrowIfNull(conferido);

        JsonObject documento = JsonNode.Parse(rascunho.Documento)!.AsObject();
        ResultadoDosModelosCitados citados = await modelos.ResolverAsync(rascunho.Id, documento, cancellationToken).ConfigureAwait(false);

        return OrdemDasCausas.Ordenar(
            [.. CausasDaLeitura(conferido.Lida), .. conferido.ProvaPresencial.Causas(), .. citados.Causas], documento);
    }

    // O motivo desativado é a mesma regra da conferência da publicação, que o aponta pela posição que o documento enviou.
    private static IEnumerable<FieldError> CausasDaLeitura(ConfiguracaoLida lida)
    {
        MotivosEscolhidos motivos = new(lida.MotivosEscolhidos, VersaoConfiguracao.NumeroDaAbertura);

        return
        [
            .. lida.Configuracao.Origem.PartesRecusadas.Select(static parte => parte.Causa),
            .. PonteiroNoDocumento.Converter(motivos.Desativados(LugaresDaDecisao.Da(lida.Configuracao)), lida.Configuracao.Origem),
        ];
    }
}
