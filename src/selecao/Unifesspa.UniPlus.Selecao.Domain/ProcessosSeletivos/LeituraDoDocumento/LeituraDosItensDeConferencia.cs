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
        string campo = $"{lista}[{banca.PosicaoNoDocumento}]";
        Result<IReadOnlyList<ItemDeConferencia>> resolvidos = ItensDeConferenciaDaBanca.Resolver(banca.ItensDeConferencia, campo);
        IEnumerable<(string Caminho, string Codigo)> citados = banca.ItensDeConferencia.SelectMany((item, posicao) =>
            CondicoesDoDocumento.DadosCitados(item.Condicoes, $"{campo}.itensDeConferencia[{posicao}].condicoes"));
        IEnumerable<FieldError> recusas = resolvidos.Errors.Concat(CondicoesDoDocumento.DadosInexistentes(citados.Distinct(), cadastros));
        return new(resolvidos.Value, [.. recusas.Select(erro =>
            new RecusaDaParte(lista, erro.Field!, banca.PosicaoNoDocumento, banca.Chave, erro.Error))]);
    }
}
