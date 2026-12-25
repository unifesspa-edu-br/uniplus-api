namespace Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;

using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Soma as recusas na ordem da fase, da chamada, dos formulários, do resultado e do ato de convocação. Só a lista que
/// passou por todas é comparada com a que foi consultada, e só a igual é convocada. Não lê nem grava.
/// </summary>
internal static class ConferenciaDaChamada
{
    public static Result<Chamada> Conferir(
        string? resumoConsultado,
        Result<Chamada> chamada,
        IReadOnlyList<FormularioSemPrazoDeEnvio> semPrazo,
        Result<PropostaDaChamada> proposta,
        IReadOnlyList<FieldError> doAto)
    {
        List<FieldError> recusas =
        [
            .. proposta.Errors.Where(EhDaFase),
            .. chamada.Errors,
            .. semPrazo.Select(RecusaDoFormulario),
            .. proposta.Errors.Where(EhDoResultado),
            .. doAto,
        ];

        return recusas.Count > 0
            ? Result<Chamada>.ValidationFailure(recusas)
            : ConvocarSeForAConsultada(resumoConsultado, chamada.Value!, proposta.Value!);
    }

    private static bool EhDaFase(FieldError recusa) => recusa.Error.Code == ChamadaErrorCodes.FaseSemChamadas;

    // O número inválido vem também na proposta; vale o que a própria chamada recusou.
    private static bool EhDoResultado(FieldError recusa) =>
        !EhDaFase(recusa) && recusa.Error.Code != ChamadaErrorCodes.NumeroInvalido;

    private static Result<Chamada> ConvocarSeForAConsultada(
        string? resumoConsultado, Chamada chamada, PropostaDaChamada proposta) =>
        string.Equals(resumoConsultado, proposta.CalcularResumo(), StringComparison.Ordinal)
            ? Result<Chamada>.Success(Convocar(chamada, proposta))
            : Result<Chamada>.Failure(ChamadaErrors.PropostaMudou());

    private static Chamada Convocar(Chamada chamada, PropostaDaChamada proposta)
    {
        chamada.RegistrarAtoDaClassificacao(proposta.AtoDaClassificacaoId);
        foreach (ConvocadoNaProposta convocado in proposta.Cursos.SelectMany(static curso => curso.Convocados))
        {
            chamada.Convocar(convocado.InscricaoId, convocado.Posicao, convocado.Grupo, convocado.Tipo);
        }

        return chamada;
    }

    private static FieldError RecusaDoFormulario(FormularioSemPrazoDeEnvio formulario) =>
        formulario.LimiteQueImpede == LimiteDoEnvio.Fim
            ? new FieldError("inicioDoEnvio", new DomainError(ChamadaErrorCodes.FormularioSemPrazo,
                $"O fim do envio que o edital fixa para o formulário «{formulario.Titulo}» já passou ou é anterior ao início "
                + "da chamada. Retifique o edital para retirar ou adiar essa data. Se ela ainda não passou, também é possível "
                + "antecipar o início da chamada."))
            : new FieldError("fimDoEnvio", new DomainError(ChamadaErrorCodes.FormularioSemPrazo,
                $"O edital só abre o envio do formulário «{formulario.Titulo}» depois do fim desta chamada. Adie o fim da "
                + "chamada ou retifique o edital."));
}
