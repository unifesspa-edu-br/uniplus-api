namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Se a banca ainda trabalha na análise.</summary>
public enum SituacaoDoFuncionamentoDaBanca
{
    [CodigoDeContrato("EM_FUNCIONAMENTO", "Em funcionamento", Descricao = "A unidade não encerrou a banca.")]
    EmFuncionamento = 1,

    [CodigoDeContrato("ENCERRADA", "Encerrada", Descricao = "A unidade encerrou a banca, que não recebe mais ninguém.")]
    Encerrada = 2,
}
