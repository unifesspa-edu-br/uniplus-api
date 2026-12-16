namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os itens e as condições que o documento declara numa banca.</summary>
internal static class LeituraDosItensDeConferencia
{
    internal static ValorLido<IReadOnlyList<ItemDeConferencia>?> Ler(BancaNoDocumento banca, CadastrosCitadosNoDocumento cadastros, string lista)
    {
        if (banca.ItensDeConferencia is null) return new(null, []);
        ValorLido<IReadOnlyList<ItemDeConferencia>?> resolvidos = Resolver(banca, lista);
        string campo = $"{lista}[{banca.PosicaoNoDocumento}]";
        IEnumerable<(string Caminho, string Codigo)> citados = banca.ItensDeConferencia.SelectMany((item, posicao) =>
            CondicoesDoDocumento.DadosCitados(item.Condicoes, $"{campo}.itensDeConferencia[{posicao}].condicoes"));
        IEnumerable<RecusaDaParte> recusas = CondicoesDoDocumento.DadosInexistentes(citados.Distinct(), cadastros).Select(erro =>
            new RecusaDaParte(lista, erro.Field!, banca.PosicaoNoDocumento, banca.Chave, erro.Error));
        return new(resolvidos.Valor, [.. resolvidos.Recusas, .. recusas]);
    }

    internal static ValorLido<IReadOnlyList<ItemDeConferencia>?> Resolver(BancaNoDocumento banca, string lista)
    {
        if (banca.ItensDeConferencia is null) return new(null, []);
        string campo = $"{lista}[{banca.PosicaoNoDocumento}]";
        Result<IReadOnlyList<ItemDeConferencia>> resolvidos = ItensDeConferenciaDaBanca.Resolver(banca.ItensDeConferencia, campo);
        return new(resolvidos.Value, [.. resolvidos.Errors.Select(erro =>
            new RecusaDaParte(lista, erro.Field!, banca.PosicaoNoDocumento, banca.Chave, erro.Error))]);
    }
}
