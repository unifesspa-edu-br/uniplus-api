namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>As sessões das bancas, as alterações delas e as participações das pessoas convocadas.</summary>
public interface IAgendaDasBancasRepository
{
    /// <summary>Os períodos das sessões que ainda têm participantes, em todas as chamadas das bancas.</summary>
    Task<IReadOnlyList<HorarioOcupadoDaBanca>> ListarHorariosOcupadosAsync(
        Guid processoId, IReadOnlyCollection<Guid> bancaIds, DateTimeOffset instante, CancellationToken cancellationToken);

    /// <summary>As bancas com sessões futuras que incluem a convocação.</summary>
    Task<IReadOnlyList<Guid>> ListarBancasDaConvocacaoEmSessoesFuturasAsync(
        Guid processoId, Guid convocacaoId, DateTimeOffset agora, CancellationToken cancellationToken);

    /// <summary>Bloqueia e carrega as sessões futuras com salas, na ordem do identificador.</summary>
    Task<IReadOnlyList<SessaoAgendada>> ListarSessoesFuturasComSalasAsync(
        Guid processoId, IReadOnlyCollection<Guid> bancaIds, DateTimeOffset agora, CancellationToken cancellationToken);

    /// <summary>Bloqueia até o fim da transação as sessões que forem da banca, sempre na ordem do identificador.</summary>
    Task TravarSessoesAsync(IReadOnlyCollection<Guid> sessaoIds, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>As sessões da banca em que estão as participações. A participação não muda de sessão, por isso cabe ler antes dos bloqueios.</summary>
    Task<IReadOnlyList<Guid>> ListarSessoesDasParticipacoesAsync(
        IReadOnlyCollection<Guid> participacaoIds, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>As avaliações que a banca faz das convocações. Não carrega a avaliação, e cabe ler antes dos bloqueios.</summary>
    Task<IReadOnlyList<Guid>> ListarAvaliacoesAsync(IReadOnlyCollection<Guid> convocacaoIds, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>
    /// As avaliações de quem está na sessão. Cabe ler depois do bloqueio da sessão, que impede pôr ou tirar pessoas dela.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListarAvaliacoesDaSessaoAsync(IReadOnlyCollection<Guid> sessaoIds, CancellationToken cancellationToken);

    /// <summary>Os links cifrados da sessão, ou nulos quando ela não existe ou é de outra banca. Não carrega a sessão.</summary>
    Task<LinksCifradosDaSessao?> ObterLinksAsync(Guid sessaoId, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>A sessão para alterar, ou nula quando ela não existe ou é de outra banca.</summary>
    Task<SessaoAgendada?> ObterNaBancaAsync(Guid sessaoId, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>
    /// As avaliações que a banca faz das convocações na chamada, com a participação vigente de cada uma e a sessão dela para alterar. A
    /// convocação de outra banca ou de outra chamada fica fora do resultado.
    /// </summary>
    Task<IReadOnlyList<AvaliacaoNaAgenda>> ListarAvaliacoesNaAgendaAsync(
        BancaNaChamada banca, IReadOnlyCollection<Guid> convocacaoIds, CancellationToken cancellationToken);

    /// <summary>As convocações de todas as participações da sessão, inclusive as que deixaram de valer, sem repetição.</summary>
    Task<IReadOnlyList<Guid>> ListarConvocacoesQueJaParticiparamAsync(Guid sessaoId, CancellationToken cancellationToken);

    /// <summary>
    /// As participações informadas que ainda valem na sessão, com o que já se registrou de presença em cada uma. A que não é da sessão ou
    /// deixou de valer fica fora do resultado.
    /// </summary>
    Task<IReadOnlyList<PresencaDaParticipacao>> ListarPresencasAsync(
        Guid sessaoId, IReadOnlyCollection<Guid> participacaoIds, CancellationToken cancellationToken);

    /// <summary>Quantas sessões da banca ainda não terminaram e têm alguém.</summary>
    Task<int> ContarSessoesMarcadasAsync(Guid bancaId, DateTimeOffset agora, CancellationToken cancellationToken);

    /// <summary>A presença ou a falta que vale de cada pessoa da sessão, para quem a tem.</summary>
    Task<IReadOnlyList<RegistroDaBancaNaParticipacao>> ListarRegistrosDaSessaoAsync(Guid sessaoId, CancellationToken cancellationToken);

    /// <summary>Se a pessoa da avaliação tem falta que vale na sessão em que está.</summary>
    Task<bool> TemFaltaVigenteAsync(Guid avaliacaoId, CancellationToken cancellationToken);

    /// <summary>As faltas vigentes das avaliações informadas.</summary>
    Task<IReadOnlyList<FaltaVigente>> ListarFaltasVigentesAsync(IReadOnlyCollection<Guid> avaliacaoIds, CancellationToken cancellationToken);

    /// <summary>Lê o motivo do registro de falta publicado, depois da autorização e do registro de acesso.</summary>
    Task<Guid> LerMotivoDaFaltaPublicadaAsync(FaltaPublicadaDaAvaliacao falta, CancellationToken cancellationToken);

    /// <summary>A chamada na banca, ou nula quando ela não encaminhou nenhuma convocação à banca.</summary>
    Task<ChamadaNaBanca?> ObterChamadaAsync(BancaNaChamada banca, CancellationToken cancellationToken);

    /// <summary>As participações que ainda valem na sessão.</summary>
    Task<IReadOnlyList<Guid>> ListarParticipacoesVigentesAsync(Guid sessaoId, CancellationToken cancellationToken);

    /// <summary>Devolve as pessoas com participação vigente e seus envios; exclui participações que deixaram de valer e rascunhos.</summary>
    Task<IReadOnlyList<PessoaMarcadaNaSessao>> ListarPessoasMarcadasAsync(Guid sessaoId, CancellationToken cancellationToken);

    /// <summary>Lista os envios das convocações informadas, sem rascunhos ou recursos.</summary>
    Task<IReadOnlyList<PessoaMarcadaNaSessao>> ListarEnviosDasConvocacoesAsync(IReadOnlyCollection<Guid> convocacoes, CancellationToken cancellationToken);

    /// <summary>A sessão da participação, ou nula quando ela não existe. A participação não muda de sessão, por isso cabe ler antes dos bloqueios.</summary>
    Task<SessaoDaParticipacao?> ObterSessaoDaParticipacaoAsync(Guid participacaoId, CancellationToken cancellationToken);

    /// <summary>
    /// O que o aviso à pessoa precisa saber da participação e da sessão dela, sem carregar a sessão nem ler os links, ou nulo quando a
    /// participação não existe.
    /// </summary>
    Task<ParticipacaoParaAvisar?> ObterParaAvisarAsync(Guid participacaoId, CancellationToken cancellationToken);

    /// <summary>Inclui a sessão e as participações dela na transação atual, sem confirmá-la.</summary>
    void Adicionar(SessaoAgendada sessao, IReadOnlyCollection<ParticipanteDaSessao> participantes);

    /// <summary>Inclui o registro de como a sessão estava na transação atual, sem confirmá-la.</summary>
    void Adicionar(AlteracaoDaSessao alteracao);

    /// <summary>Inclui as participações na transação atual, sem confirmá-la.</summary>
    void Adicionar(IReadOnlyCollection<ParticipanteDaSessao> participantes);

    /// <summary>Inclui os registros de presença na transação atual, sem confirmá-la.</summary>
    Task AdicionarPresencasAsync(IReadOnlyCollection<PresencaNaSessao> presencas, CancellationToken cancellationToken);
}
