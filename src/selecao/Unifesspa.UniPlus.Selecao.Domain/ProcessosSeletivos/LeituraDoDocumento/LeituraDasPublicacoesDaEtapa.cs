namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Lê os produtos, a regra de votos e os recursos publicados pela etapa.</summary>
internal static class LeituraDasPublicacoesDaEtapa
{
    internal static PublicacoesLidasDaEtapa Ler(
        EtapaNoDocumento etapa, TipoEtapaSnapshot? tipo, AvaliacaoLidaDaEtapa avaliacao, CadastrosCitadosNoDocumento cadastros)
    {
        ValorLido<IReadOnlyList<(ProdutoDaEtapa Item, int PosicaoNoDocumento)>> produtos = LeituraDosProdutosDaEtapa.Ler(etapa, cadastros);
        Result<RegraDeDivisaoDeVotos?> regraDeVotos = RegraDeDivisaoDeVotosDaEtapa.Ler(etapa.RegraDeDivisaoDeVotos, etapa.Identificacao.Nome ?? etapa.Chave);
        ValorLido<RecursosLidosDaEtapa> recursos = LeituraDosRecursosDaEtapa.Ler(etapa, produtos, tipo, avaliacao.ItensPelaChave, cadastros);

        return new(
            new([.. produtos.Valor.Select(static par => par.Item)], [.. recursos.Valor.Adotados.Select(static recurso => recurso.Recurso)], etapa.TiposDeDecisao, regraDeVotos.Value),
            produtos.Valor, recursos.Valor,
            [.. produtos.Recusas, .. RecusasDaRegraDeVotos(etapa, regraDeVotos)], recursos.Recusas);
    }

    private static IEnumerable<RecusaDaParte> RecusasDaRegraDeVotos(EtapaNoDocumento etapa, Result<RegraDeDivisaoDeVotos?> regra) =>
        regra.Errors.Select(erro => new RecusaDaParte(erro.Field, erro.Field!, etapa.PosicaoNoDocumento, etapa.Chave, erro.Error));
}
