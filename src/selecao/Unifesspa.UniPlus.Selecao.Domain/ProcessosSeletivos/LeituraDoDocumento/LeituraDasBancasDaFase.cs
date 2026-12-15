namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As bancas que a fase requer, cada uma com a cópia do tipo que o cadastro tem agora. A banca cujo tipo (o código é obrigatório no documento, e aqui só falta o que o cadastro não tem), categoria dos candidatos atendidos ou regra de deliberação o domínio recusa fica de fora inteira
/// e vira parte recusada, que aponta o campo da banca que a causa; as causas independentes da mesma banca acumulam. A banca que
/// não cabe na lista suspende o que se conclui das bancas da fase. Não confere os candidatos atendidos nem o mínimo de integrantes.
/// </summary>
internal static class LeituraDasBancasDaFase
{
    internal static ValorLido<IReadOnlyList<(BancaRequerida Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)>> Ler(IReadOnlyList<BancaNoDocumento> bancas, CadastrosCitadosNoDocumento cadastros)
    {
        string[] tipos = [.. bancas.Select(static banca => banca.TipoBancaCodigo)];
        (BancaNoDocumento Citada, ValorLido<(BancaRequerida Item, ConferenciaDaBancaDeclarada Conferencia)?> Lida)[] lidas = [.. bancas.Select((banca, indice) => (banca, Banca(banca, cadastros, tipos, indice)))];

        return new(
            [.. lidas.Where(static par => par.Lida.Valor is not null).Select(static par => (par.Lida.Valor!.Value.Item, par.Citada.PosicaoNoDocumento, par.Lida.Valor.Value.Conferencia))],
            [.. lidas.SelectMany(static par => par.Lida.Recusas)]);
    }

    private static ValorLido<(BancaRequerida Item, ConferenciaDaBancaDeclarada Conferencia)?> Banca(BancaNoDocumento banca, CadastrosCitadosNoDocumento cadastros, string[] tipos, int indice)
    {
        TipoDeBancaCopiado? tipo = cadastros.TipoDeBanca(banca.TipoBancaCodigo);
        CategoriaDeDocumentoCitada?[] categorias = [.. banca.CategoriasDocumentoCodigos.Select(cadastros.Categoria)];
        string citacao = CitacaoDaBancaNaLista.De(tipos, indice, tipo);
        DeclaracoesDaBancaLidas declaracoes = DeclaracoesDaBancaLidas.Ler(banca, cadastros, FaseDeclarada.ListaDasBancasRequeridas, citacao);
        RecusaDaParte[] recusas = [.. DoTipo(banca, tipo), .. DasCategorias(banca, categorias), .. declaracoes.Recusas];
        return recusas.Length > 0
            ? new(null, recusas)
            : new((Montada(banca, tipo!, categorias, declaracoes), declaracoes.Competencia), []);
    }

    private static BancaRequerida Montada(BancaNoDocumento banca, TipoDeBancaCopiado tipo, CategoriaDeDocumentoCitada?[] categorias, DeclaracoesDaBancaLidas declaracoes)
    {
        BancaRequerida montada = BancaRequerida.Criar(ChaveLocal.Criar(banca.Chave).Value, tipo, [.. categorias.Select(static categoria => CategoriaJulgada.Criar(categoria!.OrigemId, categoria.Codigo, categoria.Nome))], declaracoes.Regra, consequenciaDaAusencia: declaracoes.Consequencia);
        declaracoes.AplicarEm(montada);
        return montada;
    }

    private static IEnumerable<RecusaDaParte> DoTipo(BancaNoDocumento banca, TipoDeBancaCopiado? tipo) =>
        tipo is null
            ? [Recusa(banca, $"{FaseDeclarada.ListaDasBancasRequeridas}[{banca.PosicaoNoDocumento}].tipoBancaId", new DomainError(
                FaseCronogramaErrorCodes.TipoBancaNaoEncontrado,
                "O tipo de banca indicado não existe ou está desativado no cadastro."))]
            : [];

    private static IEnumerable<RecusaDaParte> DasCategorias(BancaNoDocumento banca, CategoriaDeDocumentoCitada?[] categorias) =>
        categorias
            .Select(static (categoria, posicao) => (categoria, posicao))
            .Where(static par => par.categoria is null)
            .Select(par => Recusa(banca, $"{FaseDeclarada.ListaDasBancasRequeridas}[{banca.PosicaoNoDocumento}].categoriasDocumentoIds[{par.posicao}]", new DomainError(
                FaseCronogramaErrorCodes.CategoriaDocumentoNaoEncontrada,
                "Uma categoria de documento dos candidatos atendidos pela banca não existe ou está desativada no cadastro.")));

    private static RecusaDaParte Recusa(BancaNoDocumento banca, string campo, DomainError erro) =>
        new(FaseDeclarada.ListaDasBancasRequeridas, campo, banca.PosicaoNoDocumento, banca.Chave, erro);
}
