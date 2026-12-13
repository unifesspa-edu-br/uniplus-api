namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Escreve no envelope as declarações opcionais que a banca pode ter: a distribuição dos cadastros, a sessão, a liberação da declaração de participação, as modalidades atendidas e os itens de conferência.</summary>
internal static class DeclaracoesOpcionaisDaBancaNoEnvelope
{
    internal static void Escrever(JsonObject item, BancaRequerida banca)
    {
        DistribuicaoDaBancaNoEnvelope.Escrever(item, banca.Distribuicao.LimiteDeCadastrosPorAvaliador, banca.Distribuicao.FormaDeAtribuicaoAosAvaliadores);
        SessaoELiberacaoDaBancaNoEnvelope.Escrever(item, banca.Sessao?.Forma, banca.Sessao?.Local, banca.Sessao?.EnderecoInstitucional, banca.Liberacao?.Data);
        ConferenciaDaBancaNoEnvelope.Escrever(item, banca.FiltroDeModalidadesDeclarado, banca.ModalidadesDaConvocacao, banca.ItensDeConferencia);
    }

    internal static void Escrever(JsonObject item, BancaDaEtapa banca)
    {
        DistribuicaoDaBancaNoEnvelope.Escrever(item, banca.Distribuicao.LimiteDeCadastrosPorAvaliador, banca.Distribuicao.FormaDeAtribuicaoAosAvaliadores);
        SessaoELiberacaoDaBancaNoEnvelope.Escrever(item, banca.Sessao?.Forma, banca.Sessao?.Local, banca.Sessao?.EnderecoInstitucional, banca.Liberacao?.Data);
        ConferenciaDaBancaNoEnvelope.Escrever(item, banca.FiltroDeModalidadesDeclarado, banca.ModalidadesDaConvocacao, banca.ItensDeConferencia);
    }

}
