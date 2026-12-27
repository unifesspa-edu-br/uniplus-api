namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Em que ponto está o julgamento de um recurso. Calcula-se no momento da consulta e não é gravada.</summary>
public enum SituacaoDoJulgamento
{
    /// <summary>O prazo de recurso ainda corre e a banca não pode julgar.</summary>
    [CodigoDeContrato("AGUARDANDO_FIM_DO_PRAZO", "Aguardando o fim do prazo de recurso")]
    AguardandoFimDoPrazo,

    /// <summary>O prazo de recurso terminou e há documento reenviado que ainda não foi reexaminado.</summary>
    [CodigoDeContrato("AGUARDANDO_REEXAME", "Aguardando o reexame dos documentos")]
    AguardandoReexame,

    /// <summary>O prazo de recurso terminou, não há documento por reexaminar e o julgamento ainda não foi decidido.</summary>
    [CodigoDeContrato("PRONTO_PARA_JULGAR", "Pronto para julgar")]
    ProntoParaJulgar,

    /// <summary>O julgamento já tem decisão.</summary>
    [CodigoDeContrato("DECIDIDO", "Decidido")]
    Decidido,
}
