namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Grava e lê os julgamentos de recurso. O que revela o resultado se guarda cifrado em todo julgamento. As linhas só se incluem, e dois atos
/// simultâneos se resolvem pelas chaves únicas daqui.
/// </summary>
public interface IJulgamentosDeRecurso
{
    /// <summary>Julgamentos ainda sem decisão ou encaminhamento nos lugares informados, em ordem de identificador.</summary>
    Task<IReadOnlyList<RecursoQueAguardaBanca>> ListarQueAguardamBancaAsync(
        Guid processoSeletivoId, IReadOnlyCollection<LugarDaDecisao> lugares, CancellationToken cancellationToken = default);

    /// <summary>Julgamentos de chamada sem banca e sem decisão, em ordem de identificador, sem rastrear nem decifrar.</summary>
    Task<IReadOnlyList<RecursoSemBanca>> ListarSemBancaAsync(Guid? depoisDe, int limite, CancellationToken cancellationToken = default);

    /// <summary>Tenta obter a exclusividade da conferência de recursos sem banca até o fim da transação.</summary>
    Task<bool> TentarExclusividadeDosRecursosSemBancaAsync(CancellationToken cancellationToken);

    /// <summary>A chave que impede dois primeiros julgamentos da mesma decisão contestada.</summary>
    public const string ChaveDaDecisaoContestada = "ux_julgamentos_de_recurso_decisao";

    /// <summary>A chave que impede dois julgamentos seguintes ao mesmo julgamento.</summary>
    public const string ChaveDoJulgamentoAnterior = "ux_julgamentos_de_recurso_anterior";

    /// <summary>A chave que impede a mesma decisão recorrida em dois julgamentos.</summary>
    public const string ChaveDaDecisaoRecorrida = "ux_recursos_do_julgamento_decisao";

    /// <summary>A chave que impede dois encaminhamentos com o mesmo número no mesmo julgamento.</summary>
    public const string ChaveDoNumeroDoEncaminhamento = "ux_encaminhamentos_do_recurso_numero";

    /// <summary>A chave que impede duas propostas com o mesmo número no mesmo julgamento.</summary>
    public const string ChaveDoNumeroDaProposta = "ux_propostas_do_julgamento_numero";

    /// <summary>A chave que impede dois registros de voto com o mesmo número no mesmo lugar da banca.</summary>
    public const string ChaveDoLugarDoVoto = "ux_votos_do_julgamento_lugar";

    /// <summary>A chave que impede encerrar duas vezes a votação da mesma proposta.</summary>
    public const string ChaveDaVotacaoDaProposta = "ux_votacoes_do_julgamento_proposta";

    /// <summary>A chave que impede devolver duas vezes a mesma proposta.</summary>
    public const string ChaveDaDevolucaoDaProposta = "ux_devolucoes_da_proposta_proposta";

    /// <summary>A chave que impede duas decisões no mesmo julgamento.</summary>
    public const string ChaveDaDecisaoDoJulgamento = "ux_decisoes_de_recurso_julgamento";

    /// <summary>Inclui o julgamento novo, com tudo o que ele já tem, à transação atual.</summary>
    Task AdicionarAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken = default);

    /// <summary>O endereço sem dados de pessoa; pode ser lido antes de conferir a autorização.</summary>
    Task<EnderecoDoJulgamento?> ObterEnderecoAsync(Guid processoSeletivoId, Guid julgamentoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// O julgamento completo, só se ele é do processo e o último encaminhamento dele é da banca; de outra banca, nada se lê. O que
    /// se acrescentar a ele entra na transação atual. Como o resultado volta decifrado, chame depois de conferir a autorização e,
    /// para gravar, depois das travas.
    /// </summary>
    Task<JulgamentoDeRecurso?> ObterAsync(Guid processoSeletivoId, Guid bancaId, Guid julgamentoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// O julgamento do processo cujo último encaminhamento é da banca, com os recursos que ele reúne, os encaminhamentos, as
    /// atribuições e a decisão, para conferir quem pode lê-lo. Nada é decifrado nem fica rastreado; nulo quando é de outra banca.
    /// </summary>
    Task<JulgamentoDeRecurso?> ObterDaBancaSemResultadoAsync(
        Guid processoSeletivoId, Guid bancaId, Guid julgamentoId, CancellationToken cancellationToken = default);

    /// <summary>As decisões que o recurso contesta e que nenhum julgamento reuniu ainda, na ordem em que entraram no recurso.</summary>
    Task<IReadOnlyList<DecisaoContestadaNoRecurso>> ListarDecisoesSemJulgamentoAsync(
        Guid processoSeletivoId, Guid recursoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Os recursos, de todos os processos, com decisão contestada que nenhum julgamento reuniu e que entrou no recurso antes do
    /// instante informado. Uma linha por recurso, do mais antigo ao mais novo, sem decifrar nada.
    /// </summary>
    Task<IReadOnlyList<RecursoSemJulgamento>> ListarRecursosSemJulgamentoAsync(
        DateTimeOffset recebidosAntesDe, int limite, CancellationToken cancellationToken = default);

    /// <summary>
    /// Quantos recursos do processo, em cada prazo, contestam decisão ainda sem julgamento concluído, inclusive a que nenhum
    /// julgamento reuniu. O prazo sem recurso pendente fica de fora. Nada é decifrado.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, int>> ContarRecursosSemDecisaoPorPrazoAsync(
        Guid processoSeletivoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// O último julgamento da decisão contestada pela inscrição, só com os recursos que ele reúne, os encaminhamentos, as propostas
    /// e a decisão que o conclui, para receber outro recurso, encaminhá-lo ou abrir o julgamento seguinte. As propostas vêm sem os
    /// votos, a votação e a devolução, só para se saber qual encaminhamento já tem proposta. O resultado não é decifrado, e lê-lo
    /// lança exceção. Nulo quando a decisão contestada nunca teve julgamento.
    /// </summary>
    Task<JulgamentoDeRecurso?> ObterUltimoSemResultadoAsync(
        Guid processoSeletivoId, Guid inscricaoId, DecisaoContestada contestada, CancellationToken cancellationToken = default);

    /// <summary>
    /// O julgamento do processo, com recursos, encaminhamentos, propostas sem votos, votação ou devolução, e decisão. É rastreado;
    /// o resultado não é decifrado e lê-lo lança exceção. Nulo se não existe ou é de outro processo.
    /// Chame depois de conferir a autorização; para gravar, leia de novo depois de travar as bancas.
    /// </summary>
    Task<JulgamentoDeRecurso?> ObterParaEncaminharAsync(
        Guid processoSeletivoId, Guid julgamentoId, CancellationToken cancellationToken = default);

    /// <summary>Lê os julgamentos informados que ainda não têm decisão ou encaminhamento, sem rastreamento.</summary>
    Task<IReadOnlyList<JulgamentoDeRecurso>> ListarParaEncaminharAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> julgamentoIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Quantos julgamentos do processo estão na banca, pelo último encaminhamento, ainda sem decisão. Nada é decifrado.
    /// </summary>
    Task<int> ContarSemDecisaoNaBancaAsync(Guid processoSeletivoId, Guid bancaId, CancellationToken cancellationToken = default);

    /// <summary>Quantidade de julgamentos sem decisão por banca informada, pelo último encaminhamento; bancas sem julgamentos ficam fora.</summary>
    Task<IReadOnlyDictionary<Guid, int>> ContarSemDecisaoPorBancaAsync(
        Guid processoSeletivoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken = default);

    /// <summary>
    /// As bancas que têm recurso do processo a julgar: a do último encaminhamento de cada julgamento ainda sem decisão. Lê só
    /// identificadores e pode ser chamada antes de conferir a autorização.
    /// </summary>
    Task<IReadOnlySet<Guid>> ListarBancasComRecursoPendenteAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Todos os julgamentos do processo, decididos ou não, cujo último encaminhamento é da banca, só com os recursos que cada um
    /// reúne, os encaminhamentos e a decisão que o conclui. Nada é decifrado nem fica rastreado.
    /// </summary>
    Task<IReadOnlyList<JulgamentoDeRecurso>> ListarEncaminhadosABancaAsync(
        Guid processoSeletivoId, Guid bancaId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Uma página dos julgamentos do processo, decididos ou não, cujo último encaminhamento é da banca, ordenados pelo
    /// identificador, que acompanha a abertura sem a garantir entre julgamentos abertos no mesmo milissegundo. Cada um
    /// vem só com os recursos, os encaminhamentos, as atribuições e a decisão. Nada é decifrado nem fica rastreado. O filtro
    /// pela situação vale no instante da primeira página, que o cursor leva às seguintes.
    /// </summary>
    Task<PaginaDeJulgamentos> ListarDaBancaAsync(Guid processoSeletivoId, Guid bancaId, FiltroDaListaDeJulgamentos filtro,
        PaginaPedida pagina, CancellationToken cancellationToken = default);

    /// <summary>
    /// Dá a forma de gravação ao que se acrescentou ao julgamento obtido. Chame depois do último ato e antes de concluir a
    /// transação: sem isso, o banco recusa as linhas novas.
    /// </summary>
    Task PrepararGravacaoAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken = default);
}
