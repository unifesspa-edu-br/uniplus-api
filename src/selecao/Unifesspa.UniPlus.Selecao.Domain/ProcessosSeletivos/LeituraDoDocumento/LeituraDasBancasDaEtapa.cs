namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As bancas que a etapa requer, cada uma com a cópia do tipo que o cadastro tem agora. A banca cujo tipo ou regra de deliberação o
/// domínio recusa fica de fora inteira e vira parte recusada, que aponta o campo da banca que a causa; as causas independentes da
/// mesma banca acumulam. A banca que não cabe na lista suspende o que se conclui das bancas da etapa. Não confere se a consequência
/// da ausência cabe no tipo nem o mínimo de integrantes, que são da declaração da etapa. A etapa não tem candidatos atendidos por
/// categoria, e o que o documento trouxesse neles não é lido.
/// </summary>
internal static class LeituraDasBancasDaEtapa
{
    internal static ValorLido<IReadOnlyList<(BancaDaEtapa Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)>> Ler(IReadOnlyList<BancaNoDocumento> bancas, CadastrosCitadosNoDocumento cadastros, CaraterEtapa? carater)
    {
        ArgumentNullException.ThrowIfNull(bancas);
        ArgumentNullException.ThrowIfNull(cadastros);

        string[] tipos = [.. bancas.Select(static banca => banca.TipoBancaCodigo)];
        (BancaNoDocumento Citada, ValorLido<(BancaDaEtapa Item, ConferenciaDaBancaDeclarada Conferencia)?> Lida)[] lidas = [.. bancas.Select((banca, indice) => (banca, Banca(banca, cadastros, tipos, indice, carater)))];

        return new(
            [.. lidas.Where(static par => par.Lida.Valor is not null).Select(static par => (par.Lida.Valor!.Value.Item, par.Citada.PosicaoNoDocumento, par.Lida.Valor.Value.Conferencia))],
            [.. lidas.SelectMany(static par => par.Lida.Recusas)]);
    }

    private static ValorLido<(BancaDaEtapa Item, ConferenciaDaBancaDeclarada Conferencia)?> Banca(BancaNoDocumento banca, CadastrosCitadosNoDocumento cadastros, string[] tipos, int indice, CaraterEtapa? carater)
    {
        TipoDeBancaCopiado? tipo = cadastros.TipoDeBanca(banca.TipoBancaCodigo);
        string campo = $"{EtapaDeclarada.ListaDasBancas}[{banca.PosicaoNoDocumento}]";
        string citacao = CitacaoDaBancaNaLista.De(tipos, indice, tipo);
        DeclaracoesDaBancaLidas declaracoes = DeclaracoesDaBancaLidas.Ler(banca, cadastros, EtapaDeclarada.ListaDasBancas, citacao);
        RecusaDaParte[] recusas = [.. DoTipo(banca, tipo, campo), .. DoPapel(banca, tipo, campo, carater), .. declaracoes.Recusas];
        return recusas.Length > 0 || tipo is null
            ? new(null, recusas)
            : new((Montada(banca, tipo, declaracoes), declaracoes.Competencia), []);
    }

    private static BancaDaEtapa Montada(BancaNoDocumento banca, TipoDeBancaCopiado tipo, DeclaracoesDaBancaLidas declaracoes)
    {
        BancaDaEtapa montada = BancaDaEtapa.Criar(ChaveLocal.Criar(banca.Chave).Value, tipo, declaracoes.Regra, null, declaracoes.Consequencia);
        declaracoes.AplicarEm(montada);
        return montada;
    }

    private static IEnumerable<RecusaDaParte> DoPapel(BancaNoDocumento banca, TipoDeBancaCopiado? tipo, string campo, CaraterEtapa? carater) =>
        ConferenciaDaDeclaracaoDaEtapa.PapelDaBancaNaEtapa(carater, tipo, $"{campo}.tipoBancaId") is { } recusa
            ? [Recusa(banca, recusa.Field!, recusa.Error)] : [];

    private static IEnumerable<RecusaDaParte> DoTipo(BancaNoDocumento banca, TipoDeBancaCopiado? tipo, string campo) =>
        tipo is null
            ? [Recusa(banca, $"{campo}.tipoBancaId", new DomainError(
                EtapaProcessoErrorCodes.TipoBancaNaoEncontradoOuInativo,
                "O tipo de banca indicado não existe ou está desativado no cadastro."))]
            : [];

    private static RecusaDaParte Recusa(BancaNoDocumento banca, string campo, DomainError erro) =>
        new(EtapaDeclarada.ListaDasBancas, campo, banca.PosicaoNoDocumento, banca.Chave, erro);
}
