namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Banca que julga o recurso contra a decisão da banca que avaliou.</summary>
public enum BancaQueJulgaORecurso
{
    [CodigoDeContrato("PROPRIA_BANCA", "Própria banca", Descricao = "A própria banca julga o recurso.")]
    PropriaBanca = 1,

    [CodigoDeContrato("OUTRA_BANCA_DA_ANALISE", "Outra banca da análise", Descricao = "Outra banca da análise julga o recurso.")]
    OutraBancaDaAnalise = 2,
}
