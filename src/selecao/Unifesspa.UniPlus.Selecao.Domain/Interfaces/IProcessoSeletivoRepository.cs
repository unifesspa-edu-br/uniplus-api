namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using ComposicaoDasBancas;

using Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Repositório único do agregado <see cref="ProcessoSeletivo"/>: carrega e
/// persiste a raiz com as entidades de configuração já modeladas (etapas e
/// atendimento especializado; as demais dimensões entram nas fatias
/// seguintes). Nenhuma entidade filha tem repositório próprio.
/// </summary>
public interface IProcessoSeletivoRepository : IRepository<ProcessoSeletivo>
{
    /// <summary>
    /// Obtém o processo com toda a configuração carregada, para <b>leitura</b> — a
    /// consulta de conformidade e o DTO do recurso. Não bloqueia a linha.
    /// </summary>
    /// <remarks>
    /// <b>Não use em handler de mutação.</b> Para mutar, use <see cref="ObterParaMutacaoAsync"/> ou, na retificação, <see cref="ObterParaRetificacaoAsync"/>.
    /// </remarks>
    Task<ProcessoSeletivo?> ObterComConfiguracaoAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Carregamento <b>de mutação</b>: a configuração completa e o <b>lock pessimista</b> da linha raiz —
    /// tudo o que um comando que altera o agregado precisa para decidir.
    /// </summary>
    /// <remarks>
    /// <b>O lock.</b> <c>SELECT ... FOR UPDATE</c> na raiz serializa os handlers concorrentes que tocam o MESMO
    /// processo (os <c>Definir*</c> e publicar). Sem ele, um <c>Definir*</c> que leu
    /// <c>Situacao = Rascunho</c> antes de uma publicação concorrente persistiria a mutação <b>depois</b> de a versão já
    /// ter sido congelada — furando o congelamento dos parâmetros na publicação (UNI-REQ-0019) sem que o guard em
    /// memória tivesse visibilidade da publicação alheia. Roda na transação ambiente do Wolverine: a segunda
    /// transação bloqueia aqui até a primeira committar.
    /// </remarks>
    Task<ProcessoSeletivo?> ObterParaMutacaoAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Impede que publicação, retificação, geração do envio e importação do retorno ocorram ao mesmo tempo
    /// para o processo. Gravações de linhas que apontam para ele continuam possíveis.
    /// O bloqueio termina ao fim da transação.
    /// </summary>
    Task TravarSemImpedirLinhasFilhasAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Carrega a configuração para retificar após tomar <c>FOR NO KEY UPDATE</c> no processo.</summary>
    Task<ProcessoSeletivo?> ObterParaRetificacaoAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Toma só o <b>lock pessimista da linha raiz</b> do processo, sem carregar o agregado.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Por que existe.</b> Há handlers que gravam fora do agregado — o ato avulso grava o
    /// registro do ato — mas decidem com conferências do tipo "ler, depois inserir" (a vaga do tipo
    /// único por objeto, o documento que não pode servir a dois atos). Sem serialização, duas
    /// requisições concorrentes passam juntas pela conferência e as duas gravam. Carregar a
    /// configuração completa só para ter o lock seria custo sem uso.
    /// </para>
    /// <para>
    /// <b>O que serializa.</b> O mesmo <c>SELECT ... FOR UPDATE</c> de
    /// <see cref="ObterParaMutacaoAsync"/>: as transações concorrentes que tocam o MESMO processo
    /// esperam aqui, inclusive a publicação e a retificação, que usa <c>FOR NO KEY UPDATE</c>. Roda na transação ambiente do
    /// Wolverine, e o lock cai no commit ou no rollback; chamar antes das conferências é o que
    /// faz a segunda transação enxergar a gravação da primeira.
    /// </para>
    /// </remarks>
    Task TravarAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Toma o bloqueio <b>compartilhado</b> da linha raiz do processo (<c>FOR SHARE</c>), sem carregar o agregado: quem decide
    /// sobre o processo sem mudá-lo convive com outro bloqueio compartilhado, inclusive o de quem calcula a classificação, e
    /// espera quem o muda (publicação e retificação, <see cref="TravarAsync"/>). Quem obtém o bloqueio primeiro decide primeiro,
    /// e a leitura que decide vem depois dele, na mesma transação. Quem grava o que o cálculo da classificação lê usa
    /// <see cref="TravarParaMudarAInscricaoAsync"/> ou um dos bloqueios exclusivos do processo.
    /// </summary>
    Task TravarParaLeituraAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Toma as duas travas de quem calcula a classificação, até o fim da transação: a do processo, compartilhada
    /// (<see cref="TravarParaLeituraAsync"/>), e depois a do cálculo da classificação do processo, exclusiva. Enquanto durarem,
    /// esperam a retificação, a publicação, a importação das notas e outro cálculo, pelas travas exclusivas, e o envio, a
    /// correção e o cancelamento da inscrição, por <see cref="TravarParaMudarAInscricaoAsync"/>. As leituras vêm depois das duas.
    /// </summary>
    /// <remarks>
    /// Todo comando que grava o que o cálculo lê (inscrição, resposta, nota, decisão de conflito do INEP, homologação das inscrições ou
    /// configuração do processo) toma antes, na mesma transação, <see cref="TravarParaMudarAInscricaoAsync"/> ou um dos bloqueios
    /// exclusivos do processo; <see cref="TravarParaLeituraAsync"/> sozinho não basta. Sem isso, o cálculo pode ser gravado com dado
    /// antigo sem recusa: mudar a nota não avança a revisão da inscrição, e só a comparação posterior mostra a diferença.
    /// </remarks>
    Task TravarParaCalcularAClassificacaoAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Toma as duas travas de quem muda um dado que o cálculo lê, como o envio, a correção e o cancelamento da inscrição, até o fim
    /// da transação: a do processo, compartilhada (<see cref="TravarParaLeituraAsync"/>), e depois a do cálculo da classificação do
    /// processo, também compartilhada. Convive com outra inscrição e espera quem calcula a classificação. As leituras vêm depois das duas.
    /// </summary>
    Task TravarParaMudarAInscricaoAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista processos paginados por cursor keyset bidirecional (ADR-0026 +
    /// ADR-0089): ordena por <c>Id</c> e retorna até <paramref name="limit"/>
    /// itens na direção <paramref name="direction"/> a partir de
    /// <paramref name="afterId"/> (ou a primeira página quando <c>null</c>),
    /// sempre em ordem ascendente, junto dos pontos de continuação de <c>prev</c>/<c>next</c>
    /// (nulas quando não há aquele lado). Implementações aplicam <c>AsNoTracking</c>.
    /// Entram os processos publicados ou encerrados e, dos demais, só os das <paramref name="unidadesDoRascunho"/>.
    /// </summary>
    Task<(IReadOnlyList<ProcessoSeletivo> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarPaginadoAsync(
        string? afterSortKey,
        Guid? afterId,
        int limit,
        PaginationDirection direction,
        IReadOnlyCollection<Guid> unidadesDoRascunho,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Adiciona a <see cref="VersaoConfiguracao"/> congelada por
    /// <see cref="ProcessoSeletivo.Publicar"/>/<see cref="ProcessoSeletivo.Retificar"/>.
    /// A versão é agregado próprio (ADR-0104) sem repositório dedicado: é o
    /// repositório do certame que a persiste, na mesma transação da publicação.
    /// </summary>
    Task AdicionarVersaoConfiguracaoAsync(VersaoConfiguracao versao, CancellationToken cancellationToken = default);

    Task<VersaoConfiguracao?> ObterVersaoPorNumeroAsync(Guid processoId, int numero, CancellationToken cancellationToken = default);

    Task<VersaoConfiguracao?> ObterVersaoAtualAsync(
        Guid processoSeletivoId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém a versão pelo identificador, só se ela é do processo informado: a versão de outro processo é ausência.
    /// Leitura <c>AsNoTracking</c>.
    /// </summary>
    Task<VersaoConfiguracao?> ObterVersaoDoProcessoAsync(
        Guid processoSeletivoId, Guid versaoId, CancellationToken cancellationToken = default);

    /// <summary>Obtém as versões pelos identificadores informados.</summary>
    Task<IReadOnlyList<VersaoConfiguracao>> ObterVersoesPorIdsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>
    /// Todas as versões de configuração do processo, da primeira à corrente, em ordem de
    /// <see cref="VersaoConfiguracao.NumeroVersao"/>. Vazia quando o processo nunca foi publicado.
    /// Leitura <c>AsNoTracking</c>.
    /// </summary>
    /// <remarks>
    /// A retificação lê a cadeia inteira na abertura: um candidato pode ter preenchido um formulário
    /// em qualquer versão publicada, e só o dado coletado em todas elas é garantido (UNI-REQ-0144).
    /// </remarks>
    Task<IReadOnlyList<VersaoConfiguracao>> ObterVersoesAsync(
        Guid processoSeletivoId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atos que criaram as versões da configuração do processo — a linhagem de atos do
    /// certame (ADR-0107). Vazio antes da primeira publicação.
    /// </summary>
    /// <remarks>
    /// É contra ela que a conferência da vaga do objeto se faz: uma retificação não disputa a
    /// vaga que a sua própria linhagem já ocupa. Sem esta lista, a conferência não distingue
    /// "a vaga está ocupada por mim" de "a vaga está ocupada por outro".
    /// </remarks>
    Task<IReadOnlyList<Guid>> ObterAtosCriadoresAsync(
        Guid processoSeletivoId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolve a <see cref="VersaoConfiguracao"/> vigente num instante (congelamento dos parâmetros na publicação, UNI-REQ-0019,
    /// ADR-0075/0076/0104): a de maior
    /// <see cref="VersaoConfiguracao.VigenteAPartirDe"/> ≤
    /// <paramref name="instante"/>, desempatada por
    /// <see cref="VersaoConfiguracao.NumeroVersao"/> decrescente.
    /// <see langword="null"/> antes da primeira publicação — a ausência aflora,
    /// sem recorrer a nada (ADR-0076) — e também quando o processo não existe
    /// ou foi excluído logicamente. Leitura <c>AsNoTracking</c>.
    /// <para>
    /// Quem ordena é a VERSÃO, pelo relógio do sistema: este seletor não lê
    /// atributo algum do ato (tipo, número, data documental) e por isso é
    /// imune a tipos de ato e à data que o documento declara — que a
    /// retificação republica inalterada, e que um acervo migrado pode trazer
    /// regredida. O instante entra explicitamente: nunca há relógio lido por
    /// dentro (ADR-0068).
    /// </para>
    /// </summary>
    Task<VersaoConfiguracao?> ObterVersaoVigenteAsync(
        Guid processoSeletivoId,
        DateTimeOffset instante,
        CancellationToken cancellationToken = default);

    Task<VersaoConfiguracao?> ObterVersaoPorAtoCriadorAsync(
        Guid atoCriadorId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// As bancas que a unidade cadastrou no processo ou às quais deu nome, na ordem do cadastro e, no mesmo instante, do
    /// identificador. Inclui as encerradas e as retiradas do edital, porque uma versão anterior ainda pode declarar a origem delas.
    /// </summary>
    Task<IReadOnlyList<BancaNoCadastroDaUnidade>> ListarBancasNoCadastroDaUnidadeAsync(
        Guid processoSeletivoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Título do processo. <see langword="null"/> quando ele não existe.
    /// </summary>
    /// <remarks>
    /// Projeção estreita: quem divulga precisa só do título, e carregar o agregado inteiro para
    /// lê-lo traria todas as coleções da configuração viva.
    /// </remarks>
    Task<string?> ObterNomeAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sigla da unidade administradora do processo, o órgão que assina os seus atos. <see langword="null"/>
    /// quando o processo não existe.
    /// </summary>
    /// <remarks>Projeção estreita, pelo mesmo motivo de <see cref="ObterNomeAsync"/>.</remarks>
    Task<string?> ObterSiglaDaUnidadeAdministradoraAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Nome da unidade administradora do processo, o da cópia congelada na criação, nunca o do cadastro de Organização
    /// Institucional hoje. <see langword="null"/> quando o processo não existe.
    /// </summary>
    /// <remarks>Projeção estreita, pelo mesmo motivo de <see cref="ObterNomeAsync"/>.</remarks>
    Task<string?> ObterNomeDaUnidadeAdministradoraAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// A unidade dona e o nome do processo, o que o acesso às inscrições precisa saber, numa consulta só.
    /// <see langword="null"/> quando o processo não existe.
    /// </summary>
    /// <remarks>Projeção estreita, pelo mesmo motivo de <see cref="ObterNomeAsync"/>.</remarks>
    Task<UnidadeENomeDoProcesso?> ObterUnidadeENomeAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// A unidade dona, a situação e se o processo já foi publicado: o que a decisão de leitura precisa
    /// saber, numa consulta só. <see langword="null"/> quando o processo não existe.
    /// </summary>
    /// <remarks>Projeção estreita, pelo mesmo motivo de <see cref="ObterNomeAsync"/>.</remarks>
    Task<EstadoDoProcesso?> ObterEstadoAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// <see langword="true"/> se existe um Processo Seletivo com este id
    /// (checagem barata via <c>AnyAsync</c>, sem materializar o agregado). Usada
    /// pelo seletor de snapshot vigente para distinguir 404 (processo
    /// inexistente) de 422 (sem publicação vigente ≤ o instante).
    /// </summary>
    Task<bool> ExisteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// <see langword="true"/> se outro processo seletivo, excluído logicamente ou não, já usa este
    /// identificador legível. A unicidade é global porque o endereço público de um certame
    /// excluído não pode ser herdado por outro.
    /// </summary>
    /// <param name="excluirId">O próprio processo, que não conflita consigo mesmo.</param>
    Task<bool> IdentificadorLegivelEmUsoAsync(
        IdentificadorLegivel identificador,
        Guid? excluirId,
        CancellationToken cancellationToken = default);
}
