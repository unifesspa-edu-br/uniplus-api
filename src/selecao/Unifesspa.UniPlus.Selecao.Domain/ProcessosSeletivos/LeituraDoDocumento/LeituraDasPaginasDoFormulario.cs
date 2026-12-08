namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Uma página lida do documento: a página que a leitura adotou, ou <see langword="null"/> quando a recusou, com a posição dela na lista
/// enviada e as recusas, no caminho da página dentro do formulário (<c>paginas[0].codigo</c>).
/// </summary>
internal sealed record PaginaLida(PaginaDoFormulario? Pagina, int PosicaoNoDocumento, IReadOnlyList<FieldError> Recusas, PaginaLidaNaEstrutura Reconhecida);

/// <summary>
/// Lê as páginas do formulário pela fábrica do domínio, na ordem enviada, e a posição na lista é a ordem da página. Acumula as recusas de
/// cada página na ordem exibição, tipo, bloco e forma da página; o tipo ou o bloco recusado impede montar a página, mas a forma dela é
/// conferida mesmo assim. A estrutura das páginas em conjunto é do formulário.
/// </summary>
internal static class LeituraDasPaginasDoFormulario
{
    internal static PaginaLida[] Ler(IReadOnlyList<PaginaNoDocumento> paginas) => [.. paginas.Select(Ler)];

    private static PaginaLida Ler(PaginaNoDocumento pagina)
    {
        int ordem = pagina.PosicaoNoDocumento + 1;
        ParteLida<PredicadoDnf> exibicao = CondicoesDoDocumento.Predicado(pagina.Exibicao, "exibicao");
        Result<TipoPaginaFormulario> tipo = TipoEBlocoDaEntrada.LerTipo(pagina.Tipo);
        Result<BlocoSistema?> bloco = TipoEBlocoDaEntrada.LerBloco(pagina.Bloco);
        FieldError[] citacoes = [.. Recusa(tipo, "tipo"), .. Recusa(bloco, "bloco")];
        (PaginaDoFormulario? montada, IReadOnlyList<FieldError> daForma) = citacoes.Length > 0
            ? (null, FormaSemMontar(pagina, ordem, tipo.IsSuccess ? tipo.Value : null, exibicao.Valor))
            : Montar(pagina, ordem, tipo.Value, bloco.Value, exibicao.Valor);
        string caminho = $"paginas[{pagina.PosicaoNoDocumento}]";

        PaginaLidaNaEstrutura reconhecida = PaginaLidaNaEstrutura.DaEntrada(pagina.Codigo, ordem,
            tipo.IsSuccess && bloco.IsSuccess ? tipo.Value : null, bloco.IsSuccess ? bloco.Value : null);
        return new(montada, pagina.PosicaoNoDocumento, [.. exibicao.Recusas.Concat(citacoes).Concat(daForma).Select(recusa => recusa.NoCaminhoDoItem(caminho))], reconhecida);
    }

    private static IEnumerable<FieldError> Recusa<T>(Result<T> lido, string campo) =>
        lido.IsFailure ? [new FieldError(campo, lido.Error!)] : [];

    private static List<FieldError> FormaSemMontar(PaginaNoDocumento pagina, int ordem, TipoPaginaFormulario? tipo, PredicadoDnf? exibicao) =>
        FormaDaPagina.Conferir(pagina.Codigo, ordem, tipo, pagina.Titulo, pagina.Descricao, pagina.Aviso, exibicao is not null);

    private static (PaginaDoFormulario? Pagina, IReadOnlyList<FieldError> Recusas) Montar(
        PaginaNoDocumento pagina, int ordem, TipoPaginaFormulario tipo, BlocoSistema? bloco, PredicadoDnf? exibicao)
    {
        Result<PaginaDoFormulario> criada = PaginaDoFormulario.Criar(
            new PaginaEstrutura(pagina.Codigo ?? string.Empty, ordem, tipo, bloco), pagina.Titulo ?? string.Empty, pagina.Descricao, pagina.Aviso, exibicao);

        return (criada.IsSuccess ? criada.Value : null, criada.Errors);
    }
}
