namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

public enum SituacaoDaConsultaAoInep
{
    /// <summary>Não há inscrições na edição.</summary>
    NaoExigida,
    /// <summary>É necessário gerar um envio válido.</summary>
    PorFazer,
    /// <summary>Há partes do envio sem retorno.</summary>
    RetornoAguardado,
    /// <summary>Todas as partes do envio têm retorno.</summary>
    Concluida,
}
