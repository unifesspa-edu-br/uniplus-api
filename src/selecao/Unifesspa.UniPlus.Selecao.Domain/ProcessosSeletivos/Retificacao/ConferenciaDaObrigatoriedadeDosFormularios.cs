namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>
/// A obrigatoriedade dos formulários na retificação (UNI-REQ-0211, UNI-REQ-0144): o formulário obrigatório que já
/// recebeu envio não passa a facultativo; a retirada de obrigatório segue recusada como alteração ainda não aceita.
/// O obrigatório sem envio que sai do documento, passa a facultativo ou muda de fase diminui o conjunto da fase de origem, e a conferência
/// devolve, por fase, as conclusões decorrentes, com os obrigatórios que restam, para quem passa a cumpri-la
/// (<see cref="ConclusaoDaFase"/>). As recusas se acumulam, uma por formulário e em ordem ordinal do código; as
/// conclusões, em ordem de fase de origem, só valem quando não há recusa. A recusa aponta o formulário pela posição dele na lista do
/// documento novo, que chega na ordem do documento.
/// </summary>
public static class ConferenciaDaObrigatoriedadeDosFormularios
{
    public static ResultadoDaObrigatoriedade Conferir(
        IReadOnlyCollection<ObrigatoriedadeDoFormularioNoDocumento> formulariosDaBase,
        IReadOnlyList<ObrigatoriedadeDoFormularioNoDocumento> formulariosNovos,
        DadosDaExecucao dados)
    {
        ArgumentNullException.ThrowIfNull(formulariosDaBase);
        ArgumentNullException.ThrowIfNull(formulariosNovos);
        ArgumentNullException.ThrowIfNull(dados);

        ObrigatoriedadeDoFormularioNoDocumento[] deixaramDeSerObrigatorios = DeixaramDeSerObrigatorios(formulariosDaBase, formulariosNovos);
        HashSet<CodigoDoFormulario> facultativosNaNova = [.. formulariosNovos.Where(static f => !f.Obrigatorio).Select(static f => f.Codigo)];

        return new ResultadoDaObrigatoriedade(
            [.. deixaramDeSerObrigatorios.Where(f => dados.FormulariosComEnvio.Contains(f.Codigo) && facultativosNaNova.Contains(f.Codigo)).Select(formulario => Recusa(formulario, formulariosNovos))],
            ConclusoesDecorrentes(deixaramDeSerObrigatorios.Where(f => !dados.FormulariosComEnvio.Contains(f.Codigo)), formulariosNovos));
    }

    private static ObrigatoriedadeDoFormularioNoDocumento[] DeixaramDeSerObrigatorios(
        IReadOnlyCollection<ObrigatoriedadeDoFormularioNoDocumento> formulariosDaBase, IReadOnlyCollection<ObrigatoriedadeDoFormularioNoDocumento> formulariosNovos)
    {
        HashSet<(CodigoDoFormulario, Guid)> aindaObrigatorios = [.. formulariosNovos.Where(static f => f.Obrigatorio).Select(static f => (f.Codigo, f.TipoFaseOrigemId))];

        return
        [
            .. formulariosDaBase
                .Where(f => f.Obrigatorio && !aindaObrigatorios.Contains((f.Codigo, f.TipoFaseOrigemId)))
                .OrderBy(static f => f.Codigo, CodigoDoFormulario.OrdemOrdinal),
        ];
    }

    private static IReadOnlyList<ConclusaoDecorrente> ConclusoesDecorrentes(
        IEnumerable<ObrigatoriedadeDoFormularioNoDocumento> semEnvio, IReadOnlyCollection<ObrigatoriedadeDoFormularioNoDocumento> formulariosNovos) =>
        [
            .. semEnvio
                .Select(static f => f.TipoFaseOrigemId)
                .Distinct()
                .Order()
                .Select(fase => new ConclusaoDecorrente(
                    fase,
                    [.. formulariosNovos.Where(f => f.Obrigatorio && f.TipoFaseOrigemId == fase).Select(static f => f.Codigo).Order(CodigoDoFormulario.OrdemOrdinal)])),
        ];

    private static FieldError Recusa(ObrigatoriedadeDoFormularioNoDocumento formulario, IReadOnlyList<ObrigatoriedadeDoFormularioNoDocumento> formulariosNovos) => new(
        $"formularios[{PosicaoNoDocumento(formulario, formulariosNovos)}]",
        new DomainError(
            RetificacaoErrorCodes.FormularioObrigatorioComEnvioNaoViraFacultativo,
            $"O formulário '{formulario.Codigo.Valor}' já recebeu envio de candidato e não passa de obrigatório a facultativo."));

    private static int PosicaoNoDocumento(ObrigatoriedadeDoFormularioNoDocumento formulario, IReadOnlyList<ObrigatoriedadeDoFormularioNoDocumento> formulariosNovos) =>
        formulariosNovos.Select(static (novo, posicao) => (novo.Codigo, posicao)).First(par => par.Codigo == formulario.Codigo).posicao;
}

/// <summary>As recusas da obrigatoriedade e as conclusões decorrentes que a retificação registra se não houver recusa.</summary>
public sealed record ResultadoDaObrigatoriedade(IReadOnlyList<FieldError> Recusas, IReadOnlyList<ConclusaoDecorrente> ConclusoesDecorrentes);
