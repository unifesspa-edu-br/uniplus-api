namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>
/// O pedido de apresentar ou alterar: o que há para a pessoa no prazo, o envio na forma em que se grava, os arquivos dele e as recusas do
/// formulário.
/// </summary>
public sealed record PedidoDeRecurso(
    SituacaoNoPrazo Situacao, EnvioDoRecurso Envio, ArquivosDoRecurso Arquivos, IReadOnlyList<FieldError> RecusasDoFormulario, DateTimeOffset Instante)
{
    internal PrazoDeRecurso Prazo => Situacao.Resultado.Prazo;

    internal Inscricao Inscricao => Situacao.Inscricao;

    internal string NumeroDaInscricao => Inscricao.Estado.NumeroInscricao!;
}
