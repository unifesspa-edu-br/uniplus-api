namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As avaliações que cada banca faz das convocações que recebeu e o histórico de quem ficou com cada uma.</summary>
public interface IAvaliacoesDaConvocacaoRepository
{
    /// <summary>
    /// Bloqueia a avaliação até o fim da transação, se ela for da banca: de quem disputa o mesmo cadastro, o segundo espera o primeiro.
    /// </summary>
    Task TravarAsync(Guid avaliacaoId, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>Bloqueia até o fim da transação as avaliações que forem da banca, sempre na ordem do identificador.</summary>
    Task TravarAsync(IReadOnlyCollection<Guid> avaliacaoIds, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>
    /// Bloqueia em modo compartilhado, até o fim da transação, as avaliações da inscrição em todas as bancas: quem reenvia documentos
    /// espera o parecer em andamento, e o parecer espera o reenvio em andamento.
    /// </summary>
    Task TravarDaInscricaoParaLeituraAsync(Guid inscricaoId, CancellationToken cancellationToken);

    /// <summary>
    /// A atribuição que vale para cada avaliação da banca, nula na que ninguém recebeu, sem carregar a avaliação para alterar. A que não
    /// existe ou é de outra banca fica fora do resultado.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, Guid?>> ObterAtribuicoesVigentesAsync(
        IReadOnlyCollection<Guid> avaliacaoIds, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>Os cadastros para alterar, sem os que não existem ou são de outra banca.</summary>
    Task<IReadOnlyList<CadastroNaBanca>> ListarNaBancaAsync(
        IReadOnlyCollection<Guid> avaliacaoIds, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>O cadastro para alterar, ou nulo quando ele não existe ou é de outra banca.</summary>
    Task<CadastroNaBanca?> ObterNaBancaAsync(Guid avaliacaoId, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>
    /// Quantos cadastros em análise estão com a designação. Não conta o que já tem parecer vigente nem o de pré-análise concluída,
    /// reaberta ou não.
    /// </summary>
    Task<int> ContarDaDesignacaoAsync(Guid designacaoId, CancellationToken cancellationToken);

    /// <summary>Quantas avaliações da chamada cada banca recebeu e concluiu, só com as bancas que receberam alguma.</summary>
    Task<IReadOnlyList<AvaliacoesDaBanca>> ContarPorBancaAsync(ChamadaAvaliada chamada, CancellationToken cancellationToken);

    /// <summary>As avaliações das inscrições informadas na chamada, em todas as bancas, sem as carregar para alterar.</summary>
    Task<IReadOnlyList<AvaliacaoNaAnalise>> ListarDasInscricoesAsync(
        ChamadaAvaliada chamada, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken);

    /// <summary>
    /// As pessoas que avaliaram cada uma das avaliações informadas: quem assinou parecer, mesmo substituído depois, e quem
    /// integrou a banca em alguma votação encerrada, tenha ou não votado. A avaliação sem nenhum desses registros não consta.
    /// Nada é decifrado.
    /// </summary>
    /// <remarks>
    /// O vínculo entre a pessoa e a avaliação é dado pessoal protegido: não vai a resposta, mensagem, evento nem log.
    /// </remarks>
    Task<ILookup<Guid, PessoaDaBanca>> ListarQuemAvaliouAsync(
        IReadOnlyCollection<Guid> avaliacaoIds, CancellationToken cancellationToken);

    /// <summary>Os pareceres informados com os documentos, numa leitura só, sem os carregar para alterar.</summary>
    Task<IReadOnlyList<ParecerDaBanca>> ListarPareceresAsync(IReadOnlyCollection<Guid> parecerIds, CancellationToken cancellationToken);

    /// <summary>Quantas pessoas a banca recebeu e ainda não têm o resultado dela.</summary>
    Task<int> ContarSemResultadoNaBancaAsync(Guid bancaId, CancellationToken cancellationToken);

    /// <summary>Inclui o registro do histórico na transação atual, sem confirmá-la.</summary>
    void Adicionar(AtribuicaoDaAvaliacao atribuicao);

    /// <summary>
    /// O último parecer registrado para a avaliação, mesmo que o cadastro tenha sido devolvido depois, com os documentos e sem o
    /// carregar para alterar; nulo quando não há.
    /// </summary>
    Task<ParecerDaBanca?> ObterUltimoParecerAsync(Guid avaliacaoId, CancellationToken cancellationToken);

    /// <summary>O último parecer registrado entre as avaliações, com a banca da designação que assinou.</summary>
    Task<UltimoParecer?> ObterUltimoRegistradoAsync(IReadOnlyCollection<Guid> avaliacaoIds, CancellationToken cancellationToken);

    /// <summary>O parecer que a avaliação indica como vigente, com os documentos e sem o carregar para alterar. Parecer nunca é apagado.</summary>
    Task<ParecerDaBanca> ObterParecerAsync(Guid parecerId, CancellationToken cancellationToken);

    /// <summary>Inclui o parecer e as decisões dele na transação atual, sem confirmá-la.</summary>
    void AdicionarParecer(ParecerDaBanca parecer);

    /// <summary>A devolução mais recente do cadastro, sem a carregar para alterar; nula quando ele nunca foi devolvido.</summary>
    Task<DevolucaoDaAvaliacao?> ObterUltimaDevolucaoAsync(Guid avaliacaoId, CancellationToken cancellationToken);

    /// <summary>Inclui o registro da devolução na transação atual, sem confirmá-la.</summary>
    void AdicionarDevolucao(DevolucaoDaAvaliacao devolucao);

    void AdicionarConclusao(ConclusaoDaPreAnalise conclusao);

    /// <summary>A conclusão mais recente da avaliação, sem os pedidos e sem a carregar para alterar; nulo quando não há.</summary>
    Task<ConclusaoDaPreAnalise?> ObterUltimaConclusaoAsync(Guid avaliacaoId, CancellationToken cancellationToken);

    void AdicionarReabertura(ReaberturaDaPreAnalise reabertura);

    /// <summary>
    /// A reabertura da última conclusão da pré-análise, sem a carregar para alterar, numa só consulta; nula quando a pré-análise nunca
    /// foi concluída ou a última conclusão continua valendo. Só a devolução pela banca traz justificativa.
    /// </summary>
    Task<ReaberturaDaPreAnalise?> ObterReaberturaDaUltimaConclusaoAsync(Guid avaliacaoId, CancellationToken cancellationToken);

    /// <summary>
    /// As bancas em que o cadastro de uma convocação está em análise: alguém o recebeu e ainda não o concluiu. Cadastro livre, só
    /// reservado ou concluído fica de fora.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListarBancasComCadastroEmAnaliseAsync(
        Guid inscricaoId, Guid convocacaoId, CancellationToken cancellationToken);

    /// <summary>
    /// As bancas, em cada chamada, com algum cadastro em análise, na mesma medida de <see cref="ListarBancasComCadastroEmAnaliseAsync"/>.
    /// </summary>
    Task<IReadOnlyList<BancaNaChamada>> ListarBancasEChamadasComCadastroEmAnaliseAsync(CancellationToken cancellationToken);

    /// <summary>Os cadastros em análise que a banca recebeu na chamada, sem os carregar para alterar.</summary>
    Task<IReadOnlyList<CadastroNaBanca>> ListarEmAnaliseNaChamadaAsync(BancaNaChamada banca, CancellationToken cancellationToken);

    /// <summary>As conclusões da pré-análise dos cadastros de uma convocação, com os pedidos, da mais antiga à mais recente.</summary>
    Task<IReadOnlyList<ConclusaoDaConvocacao>> ListarConclusoesDaConvocacaoAsync(
        Guid inscricaoId, Guid convocacaoId, CancellationToken cancellationToken);

    /// <summary>
    /// A versão da linha da avaliação no banco, a do controle de concorrência, como foi lida ou gravada por último. Só vale para a
    /// avaliação carregada para alterar.
    /// </summary>
    uint ObterVersaoDaLinha(AvaliacaoDaConvocacao avaliacao);

    /// <summary>
    /// Faz a gravação dar uma versão nova à linha da avaliação, mesmo sem valor mudado, e conferir a que foi lida. Só vale para a
    /// avaliação carregada para alterar.
    /// </summary>
    void RenovarVersaoDaLinha(AvaliacaoDaConvocacao avaliacao);
}

/// <param name="BancaId">A banca de pré-análise que concluiu.</param>
public sealed record ConclusaoDaConvocacao(ConclusaoDaPreAnalise Conclusao, Guid BancaId);
