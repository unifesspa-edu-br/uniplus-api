namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public static class ConferenciaDosPrazosEmEncerramento
{
    public static IReadOnlyList<FieldError> Conferir(IReadOnlyList<FormularioProcesso> formularios, IReadOnlyList<FaseCronograma> fases, DadosDaExecucao execucao)
    {
        ArgumentNullException.ThrowIfNull(formularios);
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(execucao);
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(fases);
        return [.. formularios.Select((formulario, indice) => (formulario, indice))
            .Where(formularioComPosicao => execucao.PrazosVencidosAEncerrar.TryGetValue(formularioComPosicao.formulario.Codigo, out DateTimeOffset fim)
                && fim < execucao.Instante && PrazosDeEnvioDosFormularios.Resolvido(formularioComPosicao.formulario, cronograma).Fim != fim)
            .Select(formularioComPosicao => Recusa(fases, formularioComPosicao.formulario, formularioComPosicao.indice, execucao))];
    }

    private static FieldError Recusa(IReadOnlyList<FaseCronograma> fases, FormularioProcesso formulario, int indice, DadosDaExecucao execucao)
    {
        DateTimeOffset fim = execucao.PrazosVencidosAEncerrar[formulario.Codigo];
        string campo = formulario.PrazoDeEnvio?.Fim is not null
            ? $"formularios[{indice}].fimDoEnvio"
            : $"fases[{fases.ToList().FindIndex(fase => fase.Id == formulario.FaseId)}].fim";
        string fimFormatado = FormatacaoDeInstante.Formatar(fim, execucao.FusoInstitucional);
        return new FieldError(campo, new DomainError(RetificacaoErrorCodes.PrazoVencidoAindaEmEncerramento,
            $"O prazo de envio do formulário '{formulario.Codigo.Valor}' terminou em {fimFormatado}, no horário de {FusoInstitucional.Nome}, e ainda está sendo encerrado nas inscrições, o que o sistema faz sozinho. Envie a retificação de novo depois que o encerramento terminar."));
    }
}
