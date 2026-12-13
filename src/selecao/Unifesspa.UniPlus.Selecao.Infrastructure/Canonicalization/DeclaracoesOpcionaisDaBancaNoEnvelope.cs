namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Escreve na banca as declarações opcionais que ela pode ter: a distribuição dos cadastros, a sessão e a liberação da declaração de participação.</summary>
internal static class DeclaracoesOpcionaisDaBancaNoEnvelope
{
    internal static void Escrever(JsonObject item, BancaRequerida banca)
    {
        DistribuicaoDaBancaNoEnvelope.Escrever(item, banca.LimiteDeCadastrosPorAvaliador, banca.FormaDeAtribuicaoAosAvaliadores);
        SessaoELiberacaoDaBancaNoEnvelope.Escrever(item, banca.FormaDaSessao, banca.LocalDaSessao, banca.EnderecoInstitucionalDaSessao, banca.DataDeLiberacaoDaDeclaracao);
    }

    internal static void Escrever(JsonObject item, BancaDaEtapa banca)
    {
        DistribuicaoDaBancaNoEnvelope.Escrever(item, banca.LimiteDeCadastrosPorAvaliador, banca.FormaDeAtribuicaoAosAvaliadores);
        SessaoELiberacaoDaBancaNoEnvelope.Escrever(item, banca.FormaDaSessao, banca.LocalDaSessao, banca.EnderecoInstitucionalDaSessao, banca.DataDeLiberacaoDaDeclaracao);
    }
}
