namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DadosDosRecursosExibidos(DadosDasPessoasNaAnalise pessoas,
    ICadastroDaBancaRepository cadastros, IChamadasPublicadasReader chamadas)
{
    internal async Task<RecursoSemBancaDto[]> LerAsync(
        FaseComRecursosSemBanca fase, IReadOnlyList<RecursoComSituacao> recursos, CancellationToken cancellationToken)
    {
        Guid[] inscricoes = [.. recursos.Select(static item => item.Recurso.InscricaoId).Distinct()];
        Dictionary<Guid, string> numeros = (await pessoas.NumerosAsync(fase.ProcessoSeletivoId, inscricoes, cancellationToken).ConfigureAwait(false)).ToDictionary();
        Dictionary<Guid, string> nomes = (await pessoas.NomesAsync(fase.ProcessoSeletivoId, inscricoes, cancellationToken).ConfigureAwait(false)).ToDictionary();
        Guid[] bancas = [.. recursos.SelectMany(static item => (item.BancasDaChamada?.QueAtendem ?? item.BancasForaDeChamada))
            .Select(static banca => banca.Id).Distinct()];
        Dictionary<Guid, CadastroNaRevisao> cadastradas = (await cadastros.ListarParaLeituraAsync(
            fase.ProcessoSeletivoId, bancas, cancellationToken).ConfigureAwait(false)).ToDictionary();
        ChamadaPublicadaView[] publicadas = recursos.Any(static item => item.Recurso.ChamadaId is not null)
            ? [.. await chamadas.DoProcessoAsync(fase.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false)] : [];
        return [.. recursos.Select(item => Montar(fase, item, numeros, nomes, cadastradas, publicadas))];
    }

    private static RecursoSemBancaDto Montar(FaseComRecursosSemBanca fase, RecursoComSituacao item,
        Dictionary<Guid, string> numeros, Dictionary<Guid, string> nomes,
        Dictionary<Guid, CadastroNaRevisao> cadastradas, ChamadaPublicadaView[] publicadas) =>
        LinhaDoRecursoSemBanca.Montar(new DadosDaLinhaDoRecurso
        {
            ProcessoId = fase.ProcessoSeletivoId,
            Recurso = item.Recurso,
            Lugar = Lugar(fase, item),
            Opcoes = item.Opcoes,
            BancasDaChamada = item.BancasDaChamada,
            BancasForaDeChamada = item.BancasForaDeChamada,
            BancaDoParecerId = item.BancaDoParecerId,
            NumeroInscricao = Numero(numeros, item.Recurso),
            Nome = nomes.GetValueOrDefault(item.Recurso.InscricaoId),
            Cadastros = cadastradas,
            NumeroChamada = publicadas.FirstOrDefault(chamada => chamada.ChamadaId == item.Recurso.ChamadaId)?.Numero,
            NumerosDasBancas = NumerosDasBancas(item.BancasDaChamada?.Configuracao ?? item.ConfiguracaoForaDeChamada),
        });

    // A exceção do dicionário traria a inscrição para o registro técnico.
    private static string Numero(Dictionary<Guid, string> numeros, RecursoQueAguardaBanca recurso) =>
        numeros.GetValueOrDefault(recurso.InscricaoId)
        ?? throw new InvalidOperationException($"O julgamento {recurso.JulgamentoId} é de uma inscrição sem número.");

    /// <summary>A posição de cada banca entre as da mesma análise, a partir de 1, em todas as fases da configuração.</summary>
    internal static Dictionary<Guid, int> NumerosDasBancas(ConfiguracaoPublicada? configuracao) => configuracao is null
        ? []
        : configuracao.Cronograma.CronogramaFases.SelectMany(fase => AnaliseComBancas.Da(fase, configuracao))
            .SelectMany(static analise => analise.Bancas.Select(static (banca, indice) => (banca.Id, Numero: indice + 1)))
            .ToDictionary(static item => item.Id, static item => item.Numero);

    private static LugarAlcancado Lugar(FaseComRecursosSemBanca fase, RecursoComSituacao item) =>
        fase.Lugares.Single(lugar => lugar.Lugar.TipoFaseOrigemId == item.Recurso.TipoFaseOrigemId
            && lugar.Lugar.EtapaProcessoId == item.Recurso.EtapaProcessoId);
}
