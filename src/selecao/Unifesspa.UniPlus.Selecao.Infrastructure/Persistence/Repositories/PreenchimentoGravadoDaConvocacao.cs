namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// O formulário de convocação que se grava, com o que ele tinha enviado antes. É criado antes de as linhas mudarem, porque a gravação
/// altera no lugar as do banco.
/// </summary>
internal sealed class PreenchimentoGravadoDaConvocacao
{
    private readonly List<OcorrenciaDeGrupoDaInscricaoRecord> _pessoasGuardadas;
    private readonly LinhasDaInscricao _desejadas;

    /// <param name="registro">O preenchimento do formulário nesta convocação.</param>
    /// <param name="atuais">As linhas do banco que a gravação pode alterar ou apagar.</param>
    /// <param name="desejadas">O que o formulário passa a ter.</param>
    public PreenchimentoGravadoDaConvocacao(PreenchimentoDoFormularioRecord registro, LinhasDaInscricao atuais, LinhasDaInscricao desejadas)
    {
        Registro = registro;
        EnviadosAntes = ValoresEnviados.Copiar(atuais, atuais.Ocorrencias);
        _pessoasGuardadas = atuais.Ocorrencias;
        _desejadas = desejadas;
    }

    public PreenchimentoDoFormularioRecord Registro { get; }

    public ValoresEnviados EnviadosAntes { get; }

    /// <summary>
    /// O que fica enviado. Chamar depois de gravar e de marcar o preenchimento como enviado: a pessoa mantida só então aponta para o
    /// identificador do banco, e o rascunho não conta como enviado.
    /// </summary>
    public ValoresEnviados EnviadosDepois() => ValoresEnviados.Copiar(_desejadas, _pessoasGuardadas.Concat(_desejadas.Ocorrencias));
}
