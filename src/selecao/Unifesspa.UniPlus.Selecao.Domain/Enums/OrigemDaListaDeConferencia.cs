namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>De onde vem a lista de conferência que vale para uma análise.</summary>
public enum OrigemDaListaDeConferencia
{
    [CodigoDeContrato("ESCOLHIDA_PELA_UNIDADE", "Escolhida pela unidade",
        Descricao = "A unidade escolheu a lista no cadastro; os itens são a cópia feita na escolha.")]
    EscolhidaPelaUnidade = 1,

    [CodigoDeContrato("DECLARADA_NO_EDITAL", "Declarada no edital",
        Descricao = "A unidade não escolheu lista, e valem os itens que o edital declara para a banca.")]
    DeclaradaNoEdital = 2,
}
