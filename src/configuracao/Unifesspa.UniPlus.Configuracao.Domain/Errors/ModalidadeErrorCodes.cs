namespace Unifesspa.UniPlus.Configuracao.Domain.Errors;

/// <summary>Códigos de recusa relacionados à modalidade de concorrência.</summary>
public static class ModalidadeErrorCodes
{
    /// <summary>Código da modalidade ausente.</summary>
    public const string CodigoObrigatorio = "Modalidade.CodigoObrigatorio";

    /// <summary>Código da modalidade em formato inválido.</summary>
    public const string CodigoFormatoInvalido = "Modalidade.CodigoFormatoInvalido";

    /// <summary>Nome da modalidade ausente.</summary>
    public const string NomeObrigatorio = "Modalidade.NomeObrigatorio";

    /// <summary>Nome da modalidade acima do limite.</summary>
    public const string NomeTamanho = "Modalidade.NomeTamanho";

    /// <summary>Nome já usado por outra modalidade ativa.</summary>
    public const string NomeJaExiste = "Modalidade.NomeJaExiste";

    /// <summary>Descrição da modalidade acima do limite.</summary>
    public const string DescricaoTamanho = "Modalidade.DescricaoTamanho";

    /// <summary>Pedido de alteração contém campo além de nome, descrição e base legal.</summary>
    public const string EstruturaProtegidaNaoEditavel = "Modalidade.EstruturaProtegidaNaoEditavel";

    /// <summary>Base legal da modalidade acima do limite.</summary>
    public const string BaseLegalTamanho = "Modalidade.BaseLegalTamanho";

    /// <summary>Regra cita dado que não pode ser usado nela.</summary>
    public const string RegraCitaDadoNaoCitavel = "Modalidade.RegraCitaDadoNaoCitavel";

    /// <summary>Regra cita dado desativado.</summary>
    public const string RegraCitaDadoDesativado = "Modalidade.RegraCitaDadoDesativado";

    /// <summary>Regra cita valor desativado.</summary>
    public const string RegraCitaValorDesativado = "Modalidade.RegraCitaValorDesativado";

    /// <summary>Regra cita dado conhecido após a inscrição.</summary>
    public const string RegraCitaDadoPosteriorAInscricao = "Modalidade.RegraCitaDadoPosteriorAInscricao";

    /// <summary>Regra depende da própria modalidade.</summary>
    public const string RegraDependeDaModalidade = "Modalidade.RegraDependeDaModalidade";

    /// <summary>Modalidade não encontrada.</summary>
    public const string NaoEncontrada = "Modalidade.NaoEncontrada";
}
