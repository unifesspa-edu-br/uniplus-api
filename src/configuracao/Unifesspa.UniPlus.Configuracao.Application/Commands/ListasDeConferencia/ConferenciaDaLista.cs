namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ListasDeConferencia;

using System.Text.Json;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

internal static class ConferenciaDaLista
{
    public static List<FieldError> Conferir(string? codigo, string? nome, string? descricao,
        IReadOnlyList<ItemDaListaDeclarado> itens, IReadOnlyList<DadoCandidato> dados, (bool Criacao, bool CodigoExistente) situacao, ListaDeConferencia? existente = null)
    {
        ArgumentNullException.ThrowIfNull(itens);
        ArgumentNullException.ThrowIfNull(dados);
        Dictionary<string, DescritorDadoCandidato> vocabulario = VocabularioDoCatalogo.Descritores(dados);
        Dictionary<string, DominioDeValores> dominios = VocabularioDoCatalogo.DominiosDinamicos(dados);
        return [.. ListaDeConferencia.Conferir(codigo, nome, descricao, itens, situacao.Criacao).Select(SanitizarCondicao),
            .. itens.SelectMany((item, indice) => ConferirItem(item, indice, vocabulario, dominios)),
            .. ConferirVinculos(itens, dados, existente).Select(SanitizarCondicao),
            .. situacao.CodigoExistente ? new[] { new FieldError("codigo", new DomainError(ListaDeConferenciaErrorCodes.CodigoJaExiste, "Já existe uma lista com o código informado.")) } : []];
    }

    private static IEnumerable<FieldError> ConferirItem(ItemDaListaDeclarado? item, int indice,
        IReadOnlyDictionary<string, DescritorDadoCandidato> vocabulario, IReadOnlyDictionary<string, DominioDeValores> dominios) =>
        (item?.Condicoes ?? []).SelectMany((alternativa, clausula) => (alternativa ?? []).SelectMany((entrada, posicao) =>
            entrada is null ? [] : ConferirCondicao(LeituraDasCondicoesDoItem.ParaEntrada([[entrada]])[0][0], $"itens[{indice}].condicoes[{clausula}][{posicao}]", vocabulario, dominios)));

    private static IEnumerable<FieldError> ConferirCondicao(CondicaoPrecondicaoInput entrada, string caminho,
        IReadOnlyDictionary<string, DescritorDadoCandidato> vocabulario, IReadOnlyDictionary<string, DominioDeValores> dominios)
    {
        RecusaDaCondicao? recusa = PredicadoDnfValidador.ConferirPartes(entrada, 0, 0, vocabulario, dominios, cadastro: true);
        if (recusa is null) return [];
        FieldError erro = recusa.NaCondicao with { Field = LeituraDasCondicoesDoItem.NomeDoCampo(recusa.NaCondicao.Field), Origem = null };
        erro = erro with { Error = new DomainError(erro.Error.Code, MensagemDaCondicao(erro.Error.Code)) };
        return [erro.NoCaminhoDoItem(caminho)];
    }
    private static FieldError SanitizarCondicao(FieldError erro) =>
        erro.Field?.Contains(".condicoes", StringComparison.Ordinal) == true
            ? erro with { Origem = null, Error = new DomainError(erro.Error.Code, MensagemDaCondicao(erro.Error.Code)) }
            : erro;

    private static string MensagemDaCondicao(string codigo) =>
        MensagemDoCatalogo(codigo) ?? MensagemDaForma(codigo);

    private static string? MensagemDoCatalogo(string codigo) => codigo switch
    {
        PredicadoDnfErrorCodes.DadoDesconhecido => "O dado informado não existe no catálogo de dados da pessoa candidata.",
        PredicadoDnfErrorCodes.OperadorIncompativelComDominio => "O operador informado não é compatível com o dado.",
        PredicadoDnfErrorCodes.ValorForaDoDominio or PredicadoDnfErrorCodes.ValorIncompativelComTipo => "O valor informado não é aceito para o dado.",
        VinculoCatalogoErrorCodes.DadoDesativado => "O dado informado está desativado no catálogo.",
        VinculoCatalogoErrorCodes.ValorDesativado => "O valor informado está desativado no catálogo.",
        VinculoCatalogoErrorCodes.DadoComProtecaoPendente => "O dado informado aguarda aprovação de proteção no catálogo.",
        _ => null,
    };

    private static string MensagemDaForma(string codigo) => codigo switch
    {
        "ClausulaDnf.ClausulaVazia" => "Uma alternativa deve ter ao menos uma condição.",
        "CondicaoDnf.DadoObrigatorio" => "Informe o dado da condição.",
        "CondicaoDnf.OperadorInvalido" => "O operador informado não é reconhecido.",
        "CondicaoDnf.FormaIncoerenteComOperador" => "Informe um valor compatível com o operador.",
        _ => "A condição informada não é válida.",
    };

    private static IReadOnlyList<FieldError> ConferirVinculos(IReadOnlyList<ItemDaListaDeclarado> itens,
        IReadOnlyList<DadoCandidato> dados, ListaDeConferencia? existente)
    {
        VinculosDeDados anteriores = VinculosGravados(existente);
        VinculosDoCampo[] campos = [.. itens.SelectMany((item, indice) => Campos(item, indice))];
        return ConferenciaNoCatalogo.VinculosNovosNosCampos(VocabularioDoCatalogo.ParaRegras(dados), anteriores, campos);
    }

    private static VinculosDeDados VinculosGravados(ListaDeConferencia? lista)
    {
        IEnumerable<(string, JsonElement)> condicoes = (lista?.Itens ?? []).SelectMany(static item =>
            item.Predicado?.NasPosicoes.Select(static p => (p.Condicao.Dado, p.Condicao.Valor)) ?? []);
        return VinculosDeDados.De([], condicoes);
    }

    private static IEnumerable<VinculosDoCampo> Campos(ItemDaListaDeclarado? item, int indice) =>
        (item?.Condicoes ?? []).SelectMany((alternativa, a) => (alternativa ?? []).SelectMany((condicao, c) =>
            condicao is null ? [] : Vinculo(condicao, $"itens[{indice}].condicoes[{a}][{c}].codigoDoDado")));

    private static IEnumerable<VinculosDoCampo> Vinculo(CondicaoSobreDadoNoDocumento condicao, string caminho)
    {
        if (string.IsNullOrWhiteSpace(condicao.CodigoDoDado)) return [];
        string dado = condicao.CodigoDoDado.Trim();
        IEnumerable<(string, JsonElement)> valores = condicao.Valor is { } valor ? [(dado, valor)] : [];
        return [new VinculosDoCampo(caminho, VinculosDeDados.De([dado], valores))];
    }

}
