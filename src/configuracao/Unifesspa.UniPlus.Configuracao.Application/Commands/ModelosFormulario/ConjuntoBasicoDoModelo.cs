namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;

using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// O conteúdo do modelo que serve à fase de inscrição com o conjunto básico de dados do candidato na seção reservada,
/// com os itens e a seção definidos pelo código.
/// </summary>
public static class ConjuntoBasicoDoModelo
{
    /// <param name="conteudo">O conteúdo de um modelo que serve à fase de inscrição.</param>
    /// <param name="formatos">O formato da resposta de cada dado de texto, em código do formato.</param>
    public static ConteudoDoModelo Mesclar(ConteudoDoModelo conteudo, IReadOnlyDictionary<string, string> formatos)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        ArgumentNullException.ThrowIfNull(formatos);
        ConteudoDoModeloInput entrada = conteudo.ParaEntrada();
        (IReadOnlyList<DadoColetadoInput> itens, IReadOnlyList<GrupoColetadoInput> grupos, IReadOnlyList<PaginaDoFormularioInput> paginas) =
            ConjuntoBasicoDaInscricao.CompletarComOConjuntoAtual(entrada.Itens ?? [], entrada.Grupos ?? [], entrada.Paginas ?? []);
        ConteudoDoModeloInput mesclado = entrada with { Itens = itens, Grupos = grupos, Paginas = paginas };
        return new LeituraDoConteudo(formatos).Ler(mesclado).ParaConteudo();
    }

    /// <summary>
    /// O conteúdo do modelo como o formulário do processo o terá depois de aplicado: no que serve à fase de
    /// inscrição, com o conjunto básico na seção reservada. A simulação do modelo tem de mostrar o que o candidato verá.
    /// </summary>
    internal static ConteudoDoModelo ComoAplicado(ModeloFormulario modelo, IReadOnlyList<DadoCandidato> dados)
    {
        ArgumentNullException.ThrowIfNull(modelo);
        return modelo.ServeAFaseDeInscricao
            ? Mesclar(modelo.Conteudo, CatalogoDoModelo.De(dados).Formatos)
            : modelo.Conteudo;
    }

    internal static (ConteudoDoModeloInput? Entrada, List<FieldError> Erros) ComASecaoDosDadosBasicos(
        ConteudoDoModeloInput? entrada, DeclaracaoDoFormulario? declaracao)
    {
        if (entrada is null || declaracao is not { ServeAFaseDeInscricao: true })
        {
            return (entrada, []);
        }

        (IReadOnlyList<DadoColetadoInput> itens, IReadOnlyList<GrupoColetadoInput> grupos, List<FieldError> erros) =
            ConjuntoBasicoDaInscricao.MesclarItens(entrada.Itens ?? [], entrada.Grupos ?? []);
        (IReadOnlyList<PaginaDoFormularioInput> paginas, List<FieldError> daSecao) =
            ConjuntoBasicoDaInscricao.MesclarPaginas(entrada.Paginas ?? []);
        return (entrada with { Itens = SeInformada(entrada.Itens, itens), Grupos = SeInformada(entrada.Grupos, grupos), Paginas = paginas }, [.. erros, .. daSecao]);
    }

    /// <summary>A lista mesclada, mas só quando o pedido a trouxe: a ausente continua ausente para ser recusada na leitura.</summary>
    private static IReadOnlyList<T>? SeInformada<T>(IReadOnlyList<T>? enviada, IReadOnlyList<T> mesclada) => enviada is null ? null : mesclada;
}
