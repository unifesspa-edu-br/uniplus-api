namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê um item do formulário pela fábrica do domínio e acumula as recusas independentes, na ordem em que orientam: o dado no catálogo
/// (existe, cópia completa, tipo de campo que admite), a forma das regras, a forma do item e a repetição do código. O documento não traz
/// o tipo de campo, a classificação nem a finalidade: vêm do catálogo citado. A fábrica só é chamada com a cópia completa e o tipo
/// resolvido, e a leitura nunca provoca a exceção dela: recusa a parte antes.
/// </summary>
internal static class LeituraDosItensColetados
{
    private const string CampoDoDado = "codigoDoDado";

    private static readonly DomainError CopiaIncompleta = new(
        ProcessoSeletivoErrorCodes.FatoComProtecaoPendente,
        "O dado do candidato não tem, no catálogo, a hipótese legal, a finalidade do tratamento e a descrição que o item copia; peça ao administrador do catálogo que as complete.");

    private static readonly DomainError OrdemInvalida = new(
        ItemFormularioErrorCodes.OrdemInvalida, "A ordem do item precisa ser um número inteiro que cabe no campo.");

    private static readonly DomainError SemTipoDeCampo = new(
        ItemFormularioErrorCodes.TipoDeCampoIncoerenteComDominio,
        "O dado do candidato não admite nenhum tipo de campo no formulário: o campo de texto, de data e de endereço recolhe uma resposta só.");

    /// <param name="formulario">O formulário que o item adota, quando a leitura o adotou; o item de formulário recusado é lido sem ele.</param>
    /// <param name="repeticao">A recusa do código que já apareceu antes, quando é o caso.</param>
    internal static ItemLido Ler(ItemNoDocumento item, CadastrosCitadosNoDocumento cadastros, FormularioProcesso? formulario, FieldError? repeticao)
    {
        DadoDoCandidatoCitado? dado = cadastros.DadoDoCandidato(item.CodigoDoDado);
        RegrasDoItemLidas regras = RegrasDoItemLidas.Ler(item);
        InteiroLido ordem = NumeroDoDocumento.Inteiro(item.Ordem, "ordem", OrdemInvalida);
        FieldError[] recusas = [.. RecusasDoItem(item, dado, regras, ordem), .. new[] { repeticao }.OfType<FieldError>()];
        ItemLido lido = recusas.Length == 0 && dado?.TipoDeCampo is { } tipo && regras.Montadas is not null
            ? Criar(item, dado, tipo, (regras, ordem.Valor), formulario)
            : new(null, item.PosicaoNoDocumento, item.CodigoDoDado, recusas, OpcoesLidas.Nenhuma, regras);

        return lido with { Opcoes = LeituraDasOpcoesDoItem.Ler(item) };
    }

    private static IEnumerable<FieldError> RecusasDoItem(ItemNoDocumento item, DadoDoCandidatoCitado? dado, RegrasDoItemLidas regras, InteiroLido ordem) =>
    [
        .. Citacoes(item, dado),
        .. regras.Recusas,
        .. ordem.Recusas,
        .. NomesNoDocumento.DoDocumento(FormaDoItemLido(item, dado, regras, ordem)),
    ];

    private static ItemLido Criar(ItemNoDocumento item, DadoDoCandidatoCitado dado, TipoDeCampo tipo, (RegrasDoItemLidas Regras, int? Ordem) lidos, FormularioProcesso? formulario)
    {
        (RegrasDoItemLidas regras, int? ordem) = lidos;
        ApresentacaoDoCampo apresentacao = new(item.Rotulo ?? string.Empty, tipo, item.Ajuda, item.PedirConfirmacao ?? false);
        Result<FatoColetado> criado = FatoColetado.Criar(item.CodigoDoDado!, ordem, item.PaginaCodigo, apresentacao, regras.Montadas!, dado.Copia, formulario);

        return new(
            criado.IsSuccess ? criado.Value : null,
            item.PosicaoNoDocumento,
            item.CodigoDoDado,
            [.. NomesNoDocumento.DoDocumento(criado.Errors)],
            OpcoesLidas.Nenhuma,
            regras);
    }

    private static IEnumerable<FieldError> Citacoes(ItemNoDocumento item, DadoDoCandidatoCitado? dado)
    {
        if (string.IsNullOrWhiteSpace(item.CodigoDoDado))
        {
            return [];
        }

        return dado is null
            ? [new FieldError(CampoDoDado, ConferenciaNoCatalogo.FatoDesconhecido())]
            : DoDadoCitado(dado);
    }

    private static IEnumerable<FieldError> DoDadoCitado(DadoDoCandidatoCitado dado)
    {
        if (dado.Copia.Violacao() is not null)
        {
            yield return new(CampoDoDado, CopiaIncompleta);
        }

        if (dado.TipoDeCampo is null)
        {
            yield return new(CampoDoDado, SemTipoDeCampo);
        }
    }

    // A forma do item que a fábrica confere; o dado ausente do catálogo não tem formato nem cópia, e o tipo de campo recusado corta o que depende dele.
    private static List<FieldError> FormaDoItemLido(ItemNoDocumento item, DadoDoCandidatoCitado? dado, RegrasDoItemLidas regras, InteiroLido ordem)
    {
        ApresentacaoLidaDoCampo apresentacao = new(item.Rotulo, dado?.TipoDeCampo, item.Ajuda);

        return dado is null
            ? FormaDoItem.Conferir(item.CodigoDoDado, ordem.ParaConferir(0), apresentacao, null, regras.Lidas)
            : FatoColetado.ConferirForma(item.CodigoDoDado ?? string.Empty, ordem.ParaConferir(0), apresentacao, regras.Lidas, dado.Copia);
    }
}
