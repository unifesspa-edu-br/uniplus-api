namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Registra os cálculos da classificação, que nunca são alterados nem removidos.</summary>
public interface ICalculosDaClassificacaoRepository
{
    /// <summary>Adiciona o cálculo à transação atual, com todas as ofertas, participações, vagas e colocações dele.</summary>
    void Adicionar(CalculoDaClassificacao calculo);
}
