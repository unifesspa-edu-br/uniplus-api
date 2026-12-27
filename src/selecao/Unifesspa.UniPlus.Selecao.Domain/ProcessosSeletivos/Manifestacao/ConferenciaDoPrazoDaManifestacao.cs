namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;

/// <summary>
/// Confere o prazo que a equipe quer definir e devolve todas as recusas de uma vez (UNI-REQ-0429). Só deixa de rodar a
/// conferência que depende de um dado recusado.
/// </summary>
public static class ConferenciaDoPrazoDaManifestacao
{
    private const string CampoDoNumero = "numero";

    /// <summary>
    /// Confere o primeiro prazo da chamada, nesta ordem: fase organizada em chamadas, manifestação prevista, número da
    /// chamada, chamada admitida, início e fim informados, fim posterior ao início.
    /// </summary>
    /// <param name="faseOrganizadaEmChamadas">Se a fase é organizada em chamadas na configuração publicada.</param>
    /// <param name="declaracao">O que a configuração publicada declara, ou nulo quando não prevê a manifestação.</param>
    public static Result<PrazoDaManifestacaoConferido> ConferirPrimeiro(
        bool faseOrganizadaEmChamadas, ManifestacaoDeInteresse? declaracao, int? numeroDaChamada, DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        Result<NumeroDaChamada> numero = NumeroDaChamada.Criar(numeroDaChamada);
        Result<PeriodoDaManifestacao> periodo = PeriodoDaManifestacao.Criar(inicio, fim);
        FieldError[] recusas =
        [
            .. RecusasDaFase(faseOrganizadaEmChamadas),
            .. RecusasDaDeclaracao(declaracao),
            .. RecusasDaChamada(declaracao, numero),
            .. periodo.Errors,
        ];
        return recusas.Length > 0
            ? Result<PrazoDaManifestacaoConferido>.ValidationFailure(recusas)
            : Result<PrazoDaManifestacaoConferido>.Success(new(numero.Value!, periodo.Value!));
    }

    /// <summary>
    /// Confere a alteração do prazo já registrado, nesta ordem: fase organizada em chamadas, início e fim informados, fim
    /// posterior ao início, prazo que já começou. A declaração não é conferida: a retificação que a muda não derruba o
    /// prazo que a chamada já tem.
    /// </summary>
    public static Result<PeriodoDaManifestacao> ConferirAlteracao(bool faseOrganizadaEmChamadas, PrazoDaManifestacaoDeInteresse vigente,
        DateTimeOffset? inicio, DateTimeOffset? fim, DateTimeOffset agora, TimeZoneInfo fuso)
    {
        ArgumentNullException.ThrowIfNull(vigente);

        Result<PeriodoDaManifestacao> periodo = PeriodoDaManifestacao.Criar(inicio, fim);
        FieldError[] recusas =
        [
            .. RecusasDaFase(faseOrganizadaEmChamadas),
            .. periodo.Errors,
            .. vigente.Periodo.RecusasDaAlteracao(inicio, fim, agora, fuso),
        ];
        return recusas.Length > 0 ? Result<PeriodoDaManifestacao>.ValidationFailure(recusas) : periodo;
    }

    /// <summary>
    /// Confere a consulta do prazo de uma chamada, nesta ordem: fase organizada em chamadas, número da chamada. A manifestação
    /// prevista não é conferida: o prazo já registrado continua valendo depois da retificação que retira a declaração.
    /// </summary>
    public static Result<NumeroDaChamada> ConferirConsulta(bool faseOrganizadaEmChamadas, int numeroDaChamada)
    {
        Result<NumeroDaChamada> numero = NumeroDaChamada.Criar(numeroDaChamada);
        FieldError[] recusas = [.. RecusasDaFase(faseOrganizadaEmChamadas), .. RecusasDoNumero(numero)];
        return recusas.Length > 0 ? Result<NumeroDaChamada>.ValidationFailure(recusas) : numero;
    }

    private static FieldError[] RecusasDoNumero(Result<NumeroDaChamada> numero) =>
        numero.Error is { } recusa ? [new(CampoDoNumero, recusa)] : [];

    /// <summary>Recusa a fase que não é organizada em chamadas.</summary>
    public static FieldError[] RecusasDaFase(bool organizadaEmChamadas) => organizadaEmChamadas ? [] :
        [new(null, new DomainError(
            ManifestacaoDeInteresseErrorCodes.FaseSemChamadas,
            "Esta fase não é organizada em chamadas. Defina ou consulte o prazo da manifestação de interesse na fase que faz as chamadas."))];

    private static FieldError[] RecusasDaDeclaracao(ManifestacaoDeInteresse? declaracao) => declaracao is not null ? [] :
        [new(null, new DomainError(
            ManifestacaoDeInteresseErrorCodes.NaoPrevista,
            "A configuração publicada deste processo seletivo não prevê manifestação de interesse. Para definir o prazo, publique antes uma retificação que a preveja."))];

    private static FieldError[] RecusasDaChamada(ManifestacaoDeInteresse? declaracao, Result<NumeroDaChamada> numero)
    {
        DomainError? recusa = (declaracao, numero.Value) switch
        {
            (_, null) => numero.Error,
            ({ } prevista, { } chamada) => ChamadaDaManifestacao.Conferir(prevista, chamada),
            _ => null,
        };
        return recusa is null ? [] : [new(CampoDoNumero, recusa)];
    }
}
