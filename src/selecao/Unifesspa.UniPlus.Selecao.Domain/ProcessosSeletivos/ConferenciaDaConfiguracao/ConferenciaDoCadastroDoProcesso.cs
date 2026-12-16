namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere as regras necessárias para cadastrar o processo em rascunho.</summary>
public static class ConferenciaDoCadastroDoProcesso
{
    /// <summary>Devolve as recusas de identificação, declarações e conjunto na ordem da conferência.</summary>
    public static IReadOnlyList<FieldError> Conferir(ConfiguracaoDeclarada configuracao, IReadOnlyDictionary<string, DadoDoCatalogoParaOpcoes> dadosParaOpcoes, MotivosEscolhidos motivos)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(dadosParaOpcoes);
        ArgumentNullException.ThrowIfNull(motivos);
        return new RecusasDoCadastro(configuracao, dadosParaOpcoes, motivos).Conferir();
    }
}
