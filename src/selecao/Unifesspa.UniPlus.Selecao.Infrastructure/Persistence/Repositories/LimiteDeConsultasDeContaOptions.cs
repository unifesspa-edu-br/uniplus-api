namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>
/// Quantas consultas de conta pelo CPF cada pessoa faz por período e quanto dura o período (seção
/// <c>Selecao:LimiteDeConsultasDeConta</c>). Nenhum valor tem padrão no código: os dois vêm da configuração do ambiente
/// e são obrigatórios, e a API não sobe sem eles. O valor muda a partir do próximo período de cada pessoa.
/// </summary>
internal sealed class LimiteDeConsultasDeContaOptions
{
    public const string SectionName = "Selecao:LimiteDeConsultasDeConta";

    /// <summary>Maior duração aceita: um dia já deixa a pessoa sem consultar por tempo demais.</summary>
    public static readonly TimeSpan DuracaoMaxima = TimeSpan.FromDays(1);

    /// <summary>Maior quantidade aceita: um teto bem abaixo do limite do inteiro mantém a soma da reserva sem estouro.</summary>
    public const int QuantidadeMaxima = 1_000_000;

    /// <summary>Quantas consultas cada pessoa faz por período.</summary>
    public int Quantidade { get; init; }

    /// <summary>Quanto dura cada período, contado da primeira reserva da pessoa depois do vencimento do anterior.</summary>
    public TimeSpan Duracao { get; init; }
}
