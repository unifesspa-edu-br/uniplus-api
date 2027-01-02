namespace Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

internal sealed record ResultadoDaMarcacaoDasEntrevistas(int Quantidade, IReadOnlyList<object> Mensagens);

public sealed class MarcacaoDasEntrevistasDaAnalise(LeituraDaMarcacaoDasEntrevistas leitura,
    LeituraDasRegrasDaChamada chamadas, GravacaoDoEncaminhamento encaminhamentos, AgendamentoDaSessao agenda)
{
    internal async Task<ResultadoDaMarcacaoDasEntrevistas> AgendarEsperaDaAnaliseAsync(
        Guid processoId, Guid chamadaId, AnaliseDevida analise, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        DadosDaMarcacaoDasEntrevistas? dados = await leitura.LerAsync(processoId, chamadaId, analise, instante, cancellationToken).ConfigureAwait(false);
        if (dados is null) return new(0, []);
        IReadOnlyDictionary<Guid, PrimeiroDiaPermitido> dias = await chamadas.PrimeirosDiasAsync(processoId, [chamadaId], cancellationToken).ConfigureAwait(false);
        return MarcarEspera(dados, analise, dias[chamadaId], instante);
    }

    private ResultadoDaMarcacaoDasEntrevistas MarcarEspera(
        DadosDaMarcacaoDasEntrevistas dados, AnaliseDevida analise, PrimeiroDiaPermitido dia, DateTimeOffset instante)
    {
        List<object> mensagens = [];
        Dictionary<Guid, EntrevistaEscolhida?> horarios = [];
        int quantidade = 0;
        foreach (ConvocacaoEmEspera pessoa in dados.Espera)
        {
            EntrevistaEscolhida? escolha = EscolhaDaEntrevista.Escolher(instante, dia, dados.Trabalho, dados.Bancas, horarios).Entrevista;
            if (escolha is null) break;
            Marcar(pessoa, analise, escolha, dados.Bancas.First(b => b.Id == escolha.BancaId), dia, instante, mensagens);
            Ocupar(dados.Bancas, escolha);
            horarios.Remove(escolha.BancaId);
            quantidade++;
        }
        return new(quantidade, mensagens);
    }

    private void Marcar(ConvocacaoEmEspera pessoa, AnaliseDevida analise, EntrevistaEscolhida escolha,
        BancaParaEntrevista escolhida, PrimeiroDiaPermitido dia, DateTimeOffset instante, List<object> mensagens)
    {
        AvaliacaoDaConvocacao avaliacao = encaminhamentos.Adicionar(pessoa.Convocacao, analise, escolha.BancaId, instante);
        BancaDaAnalise banca = analise.Bancas.First(b => b.Id == escolha.BancaId);
        FormaDaSessao? forma = banca.Sessao is { } sessao ? CatalogoDe<FormaDaSessao>.Obter(sessao.Forma) : null;
        RegrasDaChamada regras = new(pessoa.Convocacao.VersaoConfiguracaoId, forma, dia, new(escolhida.Composicao, escolhida.Declarada));
        BancaNaChamada naChamada = new(pessoa.Convocacao.ProcessoSeletivoId, escolha.BancaId, pessoa.Convocacao.ChamadaId);
        AvaliacaoNaAgenda naAgenda = new(avaliacao.Id, pessoa.Convocacao.Id, escolha.BancaId, pessoa.Convocacao.ChamadaId, null);
        mensagens.AddRange(agenda.AgendarAutomaticamente(naChamada, new(new(escolha.Inicio, escolha.Fim), null), naAgenda, regras, instante));
    }

    private static void Ocupar(List<BancaParaEntrevista> bancas, EntrevistaEscolhida escolha)
    {
        int indice = bancas.FindIndex(b => b.Id == escolha.BancaId);
        BancaParaEntrevista banca = bancas[indice];
        bancas[indice] = banca with
        {
            PessoasDaChamada = banca.PessoasDaChamada + 1,
            SessoesOcupadas = [.. banca.SessoesOcupadas, new PeriodoDeTrabalho(escolha.Inicio, escolha.Fim)]
        };
    }
}
