namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Confere o motivo favorável e o texto do aceite, que são do parecer inteiro: obrigatórios quando todas as exigências que contam para o
/// resultado são atendidas e proibidos quando alguma não é.
/// </summary>
/// <remarks>
/// Enquanto o resultado depende de documento sem decisão, não se sabe se o aceite cabe: nada é cobrado nem proibido, mas o motivo e o
/// texto informados são conferidos.
/// </remarks>
internal static class ConferenciaDoAceite
{
    private const string CampoDoMotivo = "motivoFavoravelId";
    private const string CampoDoTexto = "textoDoAceite";

    internal static IReadOnlyList<FieldError> Conferir(
        ParecerInformado parecer, ResultadoDasExigencias resultado, IReadOnlyCollection<MotivoDoParecer> motivos) =>
    [
        .. DoMotivo(parecer.MotivoFavoravelId, resultado, motivos).Select(static recusa => new FieldError(CampoDoMotivo, recusa)),
        .. DoTexto(TextoDoParecer.DaExplicacao(parecer.TextoDoAceite), resultado).Select(static recusa => new FieldError(CampoDoTexto, recusa)),
    ];

    private static IEnumerable<DomainError> DoMotivo(
        Guid? motivoId, ResultadoDasExigencias resultado, IReadOnlyCollection<MotivoDoParecer> motivos)
    {
        if (motivoId is not { } informado)
        {
            return resultado is ResultadoDasExigencias.TodasAtendidas ? [ParecerDaBancaErrors.MotivoFavoravelNaoInformado()] : [];
        }

        bool disponivel = motivos.Contains(new MotivoDoParecer(informado, SentidoDoMotivo.Favoravel));
        return disponivel ? QuandoNaoCabe(resultado) : [ParecerDaBancaErrors.MotivoInvalido(), .. QuandoNaoCabe(resultado)];
    }

    private static IEnumerable<DomainError> DoTexto(TextoDoParecer texto, ResultadoDasExigencias resultado)
    {
        if (!texto.Informado)
        {
            return resultado is ResultadoDasExigencias.TodasAtendidas ? [ParecerDaBancaErrors.TextoDoAceiteNaoInformado()] : [];
        }

        return [.. texto.Recusas, .. QuandoNaoCabe(resultado)];
    }

    private static IReadOnlyList<DomainError> QuandoNaoCabe(ResultadoDasExigencias resultado) =>
        resultado is ResultadoDasExigencias.ComExigenciaNaoAtendida ? [ParecerDaBancaErrors.AceiteComExigenciaNaoAtendida()] : [];
}
