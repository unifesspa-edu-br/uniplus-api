namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os cadastros de uma banca numa chamada que, com o mesmo fim de prazo, impedem a pessoa candidata de enviar de novo.</summary>
/// <param name="CitacaoDaBanca">«banca {nome dado pela unidade}» ou, sem nome, a citação dela no edital, que já começa por «Banca».</param>
/// <param name="Fim">O fim efetivo do envio, com a prorrogação.</param>
/// <param name="Quantidade">Quantos cadastros, com quem quer que estejam.</param>
/// <param name="DesignacoesComCadastro">As designações que receberam esses cadastros.</param>
internal sealed record PreAnaliseSemConclusao(
    string CitacaoDaBanca, DateTimeOffset Fim, int Quantidade, IReadOnlySet<Guid> DesignacoesComCadastro);

/// <summary>
/// As pré-análises que ainda impedem o novo envio (UNI-REQ-0625) e cujo prazo termina dentro do período informado: alguém está com o
/// cadastro, não o concluiu, e o formulário que a banca confere declara que não se envia com o cadastro em análise.
/// </summary>
public sealed class PreAnalisesSemConclusao(
    CadastrosPendentesDaPreAnalise cadastrosPendentes, FormulariosDaBancaNaConvocacao formularios,
    IPreenchimentoDaConvocacaoRepository preenchimentos)
{
    /// <returns>Uma linha por fim de prazo; vazio quando a banca não é de pré-análise ou nenhum prazo dela termina no período.</returns>
    /// <exception cref="InvalidOperationException">Uma versão da configuração do processo não pôde ser lida.</exception>
    internal async Task<IReadOnlyList<PreAnaliseSemConclusao>> ListarAsync(
        ChamadasLidas lidas, BancaNaChamada banca, JanelaDeTempo periodo, CancellationToken cancellationToken)
    {
        if (BancaComPrazoNoPeriodo(lidas, banca, periodo) is not { } citacao)
        {
            return [];
        }

        IReadOnlyList<(DateTimeOffset Fim, Guid Designacao)> pendentes =
            await PendentesAsync(banca, periodo, cancellationToken).ConfigureAwait(false);
        return [.. pendentes.GroupBy(static pendente => pendente.Fim).OrderBy(static grupo => grupo.Key)
            .Select(grupo => new PreAnaliseSemConclusao(
                citacao, grupo.Key, grupo.Count(), grupo.Select(static pendente => pendente.Designacao).ToHashSet()))];
    }

    // O prazo se confere na chamada, antes de ler os cadastros: banca longe do fim não custa essa leitura.
    private static string? BancaComPrazoNoPeriodo(ChamadasLidas lidas, BancaNaChamada banca, JanelaDeTempo periodo)
    {
        if (lidas.Chamadas.FirstOrDefault(chamada => chamada.ChamadaId == banca.ChamadaId) is not { } chamada)
        {
            return null;
        }

        FormulariosDaChamada daChamada = FormulariosDe(chamada, lidas.Versoes);
        EtapaProcesso? etapa = daChamada.Versao.Lida.Configuracao.Avaliacao.Etapas
            .FirstOrDefault(etapa => etapa.Bancas.Any(daEtapa => daEtapa.Id == banca.BancaId));
        return etapa is not null && ConfereAlgumPrazoDoPeriodo(daChamada, etapa.Bancas.Single(b => b.Id == banca.BancaId), periodo)
            ? ComoSeCita(lidas.Versoes, etapa, banca.BancaId)
            : null;
    }

    private static string ComoSeCita(VersoesDoProcessoLidas versoes, EtapaProcesso etapa, Guid bancaId) =>
        versoes.NomeDaBancaDaUnidade(bancaId) is { } nome
            ? $"banca {nome}"
            : etapa.Declaracao().Bancas.Declaradas.Single(declarada => declarada.Id == bancaId).Citacao;

    private static bool ConfereAlgumPrazoDoPeriodo(FormulariosDaChamada daChamada, BancaDaEtapa banca, JanelaDeTempo periodo) =>
        banca.Tipo.Papel == PapelDaBanca.ConfereEPedeReenvio
        && FormulariosDaBancaNaConvocacao.DaProdutora(daChamada, banca).Any(pedido => TerminaNo(pedido, periodo));

    private static FormulariosDaChamada FormulariosDe(ChamadaPublicadaView chamada, VersoesDoProcessoLidas versoes)
    {
        Result<FormulariosDaChamada> lidos = FormulariosDaConvocacao.DaChamada(PedidoDaChamada.De(chamada), versoes);
        return lidos.IsSuccess
            ? lidos.Value!
            : throw new InvalidOperationException($"O prazo dos formulários da chamada não pôde ser lido ({lidos.Error!.Code}).");
    }

    // Um cadastro conta uma vez em cada fim de prazo dos formulários que ele fecha.
    private async Task<IReadOnlyList<(DateTimeOffset Fim, Guid Designacao)>> PendentesAsync(
        BancaNaChamada banca, JanelaDeTempo periodo, CancellationToken cancellationToken)
    {
        IReadOnlyList<CadastroNaBanca> cadastros =
            await cadastrosPendentes.ListarAsync(banca, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, ConvocacaoDaPessoa> convocacoes = await formularios
            .ListarDasConvocacoesAsync(banca.ProcessoSeletivoId, cadastros, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes =
            await preenchimentos.ListarSituacoesDasConvocacoesAsync([.. convocacoes.Keys], cancellationToken).ConfigureAwait(false);
        return [.. cadastros.Where(cadastro => convocacoes.ContainsKey(cadastro.ConvocacaoId)).SelectMany(cadastro =>
            FinsImpedidos(convocacoes[cadastro.ConvocacaoId], situacoes, banca.BancaId, periodo)
                .Select(fim => (fim, cadastro.Avaliacao.DesignacaoId!.Value)))];
    }

    private static IEnumerable<DateTimeOffset> FinsImpedidos(ConvocacaoDaPessoa convocacao,
        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes, Guid bancaId, JanelaDeTempo periodo)
    {
        IReadOnlySet<CodigoDoFormulario> naConvocacao =
            SituacaoDoPreenchimentoDaConvocacao.EnviadosNa(convocacao.Convocacao.Id, situacoes);
        FormularioDaChamada[] enviados =
            [.. convocacao.Formularios.Where(pedido => naConvocacao.Contains(pedido.Formulario.Codigo))];
        IReadOnlySet<string> fechados = CadastroEmAnaliseNaConvocacao.Fechados(convocacao, enviados, [bancaId]);
        return enviados.Where(pedido => fechados.Contains(pedido.Formulario.Codigo.Valor) && TerminaNo(pedido, periodo))
            .Select(static pedido => pedido.Prazo.Fim!.Value).Distinct();
    }

    private static bool TerminaNo(FormularioDaChamada pedido, JanelaDeTempo periodo) =>
        pedido.Prazo.Fim is { } fim && periodo.PosicaoDe(fim) == PosicaoNaJanela.Dentro;
}
