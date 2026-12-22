namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// A exigência que usa o arquivo enviado em outra indica uma exigência que recebe o envio de todo o público dela (ADR-0072,
/// UNI-REQ-0665). Cada família de recusa sai com todas as exigências atingidas, e as famílias saem na ordem de <see cref="Recusas"/>.
/// A indicada inexistente ou igual à própria dependente dispensa as demais. Outro formulário e fase de inscrição são limites
/// temporários, até o reaproveitamento entre formulários e o envio único na inscrição.
/// </summary>
public static class ConferenciaDaExigenciaDeEnvio
{
    private const string Campo = "exigenciaDeEnvioChave";

    internal static IReadOnlyList<Func<VinculoDeEnvio, DomainError?>> Recusas { get; } =
        [Inexistente, Propria, EmCadeia, PublicoNaoAlcancado, OutroFormulario, OutroTipo, ApresentacoesIncompativeis, NaInscricao];

    /// <summary>A mesma conferência sobre uma versão publicada, em que a leitura já repôs exigências, regras e fases por inteiro.</summary>
    public static IReadOnlyList<FieldError> Conferir(
        IReadOnlyList<DocumentoExigido> documentos, IReadOnlyList<RegraDeComprovacao> regras, IReadOnlyList<FaseCronograma> fases)
    {
        ArgumentNullException.ThrowIfNull(documentos);
        return Conferir(VinculoDeEnvio.DaLista(documentos, CaminhosDasExigencias.NaLista("exigencias", documentos.Count), regras, fases));
    }

    internal static IReadOnlyList<FieldError> Conferir(IReadOnlyList<VinculoDeEnvio> vinculos) =>
        [.. Recusas.SelectMany(recusa => DaFamilia(recusa, vinculos))];

    internal static IEnumerable<FieldError> DaFamilia(Func<VinculoDeEnvio, DomainError?> recusa, IReadOnlyList<VinculoDeEnvio> vinculos)
    {
        foreach (VinculoDeEnvio vinculo in vinculos)
        {
            if (recusa(vinculo) is { } causa)
            {
                yield return new FieldError($"{vinculo.Caminho}.{Campo}", causa);
            }
        }
    }

    private static DomainError? Inexistente(VinculoDeEnvio vinculo) =>
        vinculo.Indicada is null && vinculo.ExistenciaConferivel
            ? new(DocumentoExigidoErrorCodes.ExigenciaDeEnvioInexistente,
                $"A exigência '{vinculo.ChaveDaDependente}' usa o arquivo de '{vinculo.ChaveIndicada}', que não está entre as exigências do processo. "
                + "Indique uma exigência da lista ou retire a indicação.")
            : null;

    private static DomainError? Propria(VinculoDeEnvio vinculo) =>
        vinculo.Indicada?.Id == vinculo.Dependente.Id
            ? new(DocumentoExigidoErrorCodes.ExigenciaDeEnvioPropria,
                $"A exigência '{vinculo.ChaveDaDependente}' indica a si mesma. Retire a indicação ou escolha outra exigência.")
            : null;

    private static DomainError? EmCadeia(VinculoDeEnvio vinculo) =>
        vinculo.Origem?.ExigenciaDeEnvioChave is not null
            ? new(DocumentoExigidoErrorCodes.ExigenciaDeEnvioEmCadeia,
                $"A exigência '{vinculo.ChaveIndicada}', indicada por '{vinculo.ChaveDaDependente}', também usa o arquivo de outra. "
                + "Indique diretamente a exigência que recebe o envio.")
            : null;

    private static DomainError? PublicoNaoAlcancado(VinculoDeEnvio vinculo)
    {
        if (vinculo.Origem is not { } origem || vinculo.CobrancaDaIndicada is not { } cobranca)
        {
            return null;
        }

        string[] faltas = [.. FaltasDoPublico(origem, cobranca)];
        return faltas.Length == 0
            ? null
            : new(DocumentoExigidoErrorCodes.ExigenciaDeEnvioNaoAlcancaOPublico,
                $"A exigência '{vinculo.ChaveIndicada}', indicada por '{vinculo.ChaveDaDependente}', não é cobrada de todo o público: "
                + $"{string.Join(", ", faltas)}. Ajuste '{vinculo.ChaveIndicada}' ou retire a indicação.");
    }

    private static IEnumerable<string> FaltasDoPublico(DocumentoExigido origem, CobrancaDaExigencia cobranca)
    {
        if (origem.Aplicabilidade != Aplicabilidade.Geral)
        {
            yield return "ela não é geral";
        }

        if (cobranca.EmGrupoDeQuantidadeMinima)
        {
            yield return "ela está em grupo de quantidade mínima";
        }

        if (cobranca.Repete)
        {
            yield return "ela se repete por grupo do formulário";
        }
    }

    private static DomainError? OutroFormulario(VinculoDeEnvio vinculo) =>
        vinculo.Origem is { } origem && origem.FormularioCodigo != vinculo.Dependente.FormularioCodigo
            ? new(DocumentoExigidoErrorCodes.ExigenciaDeEnvioDeOutroFormulario,
                "Por enquanto, o arquivo enviado em um formulário não é reaproveitado em outro. "
                + $"Em '{vinculo.ChaveDaDependente}', indique uma exigência do mesmo formulário ou retire a indicação, e ela terá o próprio envio.")
            : null;

    private static DomainError? OutroTipo(VinculoDeEnvio vinculo) =>
        vinculo.Origem is { } origem && origem.TipoDocumentoOrigemId != vinculo.Dependente.TipoDocumentoOrigemId
            ? new(DocumentoExigidoErrorCodes.ExigenciaDeEnvioDeOutroTipo,
                $"As exigências '{vinculo.ChaveDaDependente}' e '{vinculo.ChaveIndicada}' pedem tipos de documento diferentes, "
                + "e a proteção do arquivo vem do tipo. Use o mesmo tipo nas duas ou retire a indicação.")
            : null;

    private static DomainError? ApresentacoesIncompativeis(VinculoDeEnvio vinculo) =>
        vinculo.Origem is not null && vinculo.CobrancaDaDependente is { } dependente && vinculo.CobrancaDaIndicada is { } origem
        && !dependente.GarantidaPor(origem)
            ? new(DocumentoExigidoErrorCodes.ApresentacoesIncompativeisComAExigenciaDeEnvio,
                $"A exigência '{vinculo.ChaveDaDependente}' pede apresentações que o envio de '{vinculo.ChaveIndicada}' não garante, "
                + "em repetição, quantidade ou identificação (mês, ano ou ocorrência). Ajuste a exigência ou retire a indicação.")
            : null;

    private static DomainError? NaInscricao(VinculoDeEnvio vinculo) =>
        vinculo.Origem is not null && vinculo.NaInscricao
            ? new(DocumentoExigidoErrorCodes.ExigenciaDeEnvioNaInscricao,
                "Por enquanto, cada exigência da fase de inscrição pede o próprio arquivo. "
                + $"Retire a indicação de '{vinculo.ChaveDaDependente}'.")
            : null;
}
