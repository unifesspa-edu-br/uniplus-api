namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>O que a unidade pode mudar no cadastro de uma banca.</summary>
public enum DadoDaBanca
{
    [CodigoDeContrato("NOME", "Nome", Descricao = "O nome da banca.")]
    Nome = 1,

    [CodigoDeContrato("LOCAL", "Local", Descricao = "O lugar em que a banca trabalha.")]
    Local = 2,

    [CodigoDeContrato("PERIODOS_DE_TRABALHO", "Períodos de trabalho", Descricao = "Os dias e horários em que a banca trabalha.")]
    PeriodosDeTrabalho = 3,
}
