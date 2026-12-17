namespace Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As causas do documento que não impedem o salvamento: as partes que a leitura do documento recusou, pelas mesmas regras de domínio
/// da gravação por dimensão e da publicação, o motivo de decisão que o
/// cadastro desativou e a prova presencial conferida no Geo. Cada causa aponta o ponto do documento, e as causas saem na ordem única do diagnóstico.
/// O documento é lido inteiro antes de gravar, para a espera pelo Geo não ficar presa à trava da linha do rascunho; o diagnóstico é a
/// previsão do que a publicação encontra, porque ela lê os cadastros de novo.
/// </summary>
public sealed class DiagnosticoDoRascunho(
    LeituraDaConfiguracaoDoDocumento leitura,
    ConferenciaDaProvaPresencialDoDocumento provaPresencial,
    ConferenciaDosAssinantesDoDocumento assinantes)
{
    /// <summary>
    /// Lê o documento inteiro uma vez e confere nele o que depende do Geo, sem tocar no rascunho.
    /// </summary>
    public async Task<Result<DocumentoConferidoAntesDeGravar>> ConferirAntesDeGravarAsync(
        DocumentoDoRascunho documento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documento);

        Result<ConfiguracaoLida> lida = await leitura
            .LerAsync(JsonNode.Parse(documento.Conteudo)!.AsObject(), VersaoConfiguracao.NumeroDaAbertura, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure)
        {
            return Result<DocumentoConferidoAntesDeGravar>.Failure(lida.Error!);
        }

        Result<IReadOnlyList<FieldError>> causas = await assinantes.ConferirAsync(lida.Value!, cancellationToken).ConfigureAwait(false);
        if (causas.IsFailure) return Result<DocumentoConferidoAntesDeGravar>.ValidationFailure(
            OrdemDasCausas.Ordenar(causas.Errors, JsonNode.Parse(documento.Conteudo)!, todasAsCausas: true));
        ProvaPresencialConferida conferida = await provaPresencial.ConferirAsync(lida.Value!.ProvaPresencial, cancellationToken).ConfigureAwait(false);
        return Result<DocumentoConferidoAntesDeGravar>.Success(new DocumentoConferidoAntesDeGravar(lida.Value, conferida, causas.Value!));
    }

    /// <summary>As causas da leitura, das opções dos dados, dos formulários, dos motivos e da prova presencial do rascunho.</summary>
    public static IReadOnlyList<FieldError> Diagnosticar(RascunhoDeProcessoSeletivo rascunho, DocumentoConferidoAntesDeGravar conferido)
    {
        ArgumentNullException.ThrowIfNull(rascunho);
        ArgumentNullException.ThrowIfNull(conferido);

        JsonObject documento = JsonNode.Parse(rascunho.Documento)!.AsObject();

        FieldError[] causasDaLeitura = [.. CausasDaLeitura(conferido.Lida)];
        IEnumerable<FieldError> causasDaProva = conferido.ProvaPresencial.Causas()
            .Where(prova => !causasDaLeitura.Any(leitura => leitura.Field == prova.Field && leitura.Error == prova.Error));
        return OrdemDasCausas.Ordenar([.. causasDaLeitura, .. causasDaProva, .. conferido.Assinantes], documento, todasAsCausas: true);
    }

    private static IEnumerable<FieldError> CausaDaEdicaoDoEnem(ConfiguracaoDeclarada configuracao) =>
        PendenciasDosFormularios.PendenciaDaEdicaoDoEnem(configuracao) is { } erro
            ? [new FieldError("/formularios", erro)] : [];

    private static IEnumerable<FieldError> CausaDaOfertaDeValores(ConfiguracaoDeclarada configuracao) =>
        PendenciasDosDados.PendenciasDeDadoColetadoSemValoresOfertados(configuracao)
            .Select(static erro => new FieldError("/formularios", erro));

    // O motivo desativado é a mesma regra da conferência da publicação, que o aponta pela posição que o documento enviou.
    private static IEnumerable<FieldError> CausasDaLeitura(ConfiguracaoLida lida)
    {
        MotivosEscolhidos motivos = new(lida.MotivosEscolhidos, VersaoConfiguracao.NumeroDaAbertura);

        return
        [
            .. lida.Configuracao.Origem.PartesRecusadas.Select(static parte => parte.Causa),
            .. PonteiroNoDocumento.Converter(ConferenciaDasOpcoesAoCongelar.Conferir(lida.Configuracao, lida.DadosParaOpcoes), lida.Configuracao.Origem),
            .. PonteiroNoDocumento.Converter(BancaDaPublicacaoPrevista.Conferir(lida.Configuracao), lida.Configuracao.Origem),
            .. CausaDaOfertaDeValores(lida.Configuracao),
            .. CausaDaEdicaoDoEnem(lida.Configuracao),
            .. PonteiroNoDocumento.Converter(motivos.Desativados(LugaresDaDecisao.Da(lida.Configuracao)), lida.Configuracao.Origem),
        ];
    }
}
