namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Por que a consulta do vínculo ativo não trouxe resposta.</summary>
public enum MotivoDaConsultaNaoObtida
{
    /// <summary>O ambiente não tem a consulta configurada, ou a configuração não foi aceita.</summary>
    Desligada,

    TempoEsgotado,

    /// <summary>A API acadêmica não pôde ser alcançada ou respondeu que está com problema.</summary>
    Indisponivel,

    /// <summary>A credencial do Uni+ foi recusada.</summary>
    AcessoRecusado,

    /// <summary>A API acadêmica recusou o pedido ou respondeu fora do contrato.</summary>
    RespostaInesperada,
}
