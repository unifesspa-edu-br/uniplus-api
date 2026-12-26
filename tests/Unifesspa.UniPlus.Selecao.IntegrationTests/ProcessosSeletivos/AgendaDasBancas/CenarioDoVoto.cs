namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.AssuncaoNaTransacaoDeTeste;

/// <summary>A pessoa de uma sessão sobre quem se vota e se registra a falta.</summary>
internal sealed record PessoaVotada(Guid SessaoId, Guid ParticipacaoId, Guid AvaliacaoId, Guid LugarId, Guid MotivoDaFaltaId);

/// <summary>Os votos e as votações são gravados pelos repositórios, sem os atos da banca, que o teste da votação pela API já cobre.</summary>
internal sealed class CenarioDoVoto(
    AgendaDasBancasNoBancoDeTeste agenda, MotivosDaFaltaDeTeste motivos, PessoaVotada pessoa, CifradorDoParecer cifrador) : IAsyncDisposable
{
    internal AgendaDasBancasNoBancoDeTeste Agenda => agenda;
    internal Guid AvaliacaoId => pessoa.AvaliacaoId;
    internal Guid SessaoId => pessoa.SessaoId;

    internal Task ComecarASessaoAsync() => AgendaDasBancasNoBancoDeTeste.ComecarAsync(agenda.Contexto, pessoa.SessaoId);

    internal Task TravarAAvaliacaoAsync(TransacaoQueRetemBloqueios transacao) =>
        new AvaliacoesDaConvocacaoRepository(transacao.Contexto, Espera)
            .TravarAsync([pessoa.AvaliacaoId], agenda.Vinculos.BancaId, CancellationToken.None);

    internal Task<Result<SessaoDaBancaGravadaDto>> FaltaAsync(TransacaoQueRetemBloqueios transacao) =>
        RegistrarAsync(transacao, new(pessoa.ParticipacaoId, "FALTA", pessoa.MotivoDaFaltaId));

    internal Task<Result<SessaoDaBancaGravadaDto>> PresencaAsync(TransacaoQueRetemBloqueios transacao) =>
        RegistrarAsync(transacao, new(pessoa.ParticipacaoId, "PRESENTE", null));

    internal Task<Result<SessaoDaBancaGravadaDto>> AlterarOLocalAsync(TransacaoQueRetemBloqueios transacao) =>
        new ComandosDaAgendaNaTransacao(transacao, agenda).AlterarAsync(
            pessoa.SessaoId, 1, AgendaDasBancasNoBancoDeTeste.Presencial with { Local = "Sala 4 do prédio de teste" });

    internal async Task<bool> HaVotoAsync() =>
        (await ComandosDaAgendaNaTransacao.Repositorio(agenda.Contexto)
            .ListarPresencasAsync(pessoa.SessaoId, [pessoa.ParticipacaoId], CancellationToken.None)).Single().TemVotoVigente;

    internal async Task VotarAsync(UniPlusDbContext contexto, int votacao)
    {
        Guid votoId = Guid.CreateVersion7();
        VotoPreparado preparado = await cifrador.CifrarAsync(new VotoEmClaro(
            new(votoId, SentidoDoMotivo.Favoravel, "Observação fictícia."), new(votoId, EscolhaDaListaId: null, []),
            [Guid.CreateVersion7()]), CancellationToken.None);
        VotoDaAvaliacao voto = VotoDaAvaliacao.Criar(pessoa.AvaliacaoId, votacao, 1,
            new(new(pessoa.LugarId, pessoa.LugarId, FuncaoNaBanca.Presidencia), 1, SentidoDoMotivo.Favoravel,
                ComandosDaAgendaNaTransacao.Autora, DateTimeOffset.UtcNow),
            preparado);
        await new VotacoesDaAvaliacaoRepository(contexto, cifrador).AdicionarAsync(new VotoRegistrado([voto], null), CancellationToken.None);
        await contexto.SaveChangesAsync();
    }

    internal async Task<VotacaoDaAvaliacao> EncerrarAsync(int numero, bool empatada)
    {
        ResultadoDaVotacao? resultado = empatada
            ? null : new(new ApuracaoDaVotacao(SentidoDoMotivo.Favoravel, 1, 0), FormaDoResultado.Unanimidade);
        VotacaoDaAvaliacao votacao = VotacaoDaAvaliacao.Criar(
            pessoa.AvaliacaoId, numero, resultado, [], ComandosDaAgendaNaTransacao.Autora, DateTimeOffset.UtcNow);
        await new VotacoesDaAvaliacaoRepository(agenda.Contexto, cifrador).AdicionarAsync(votacao, CancellationToken.None);
        await agenda.Contexto.SaveChangesAsync();
        return votacao;
    }

    internal async Task DevolverAsync(VotacaoDaAvaliacao votacao)
    {
        AvaliacaoDaConvocacao avaliacao = await agenda.Contexto.AvaliacoesDaConvocacao.AsNoTracking()
            .SingleAsync(item => item.Id == pessoa.AvaliacaoId);
        Guid devolucaoId = Guid.CreateVersion7();
        agenda.Contexto.Add(DevolucaoDaAvaliacao.DaVotacaoSemParecer(avaliacao, votacao, devolucaoId, ComandosDaAgendaNaTransacao.Autora,
            await cifrador.CifrarAsync(new ConteudoDaDevolucao(devolucaoId, TextoSensivel.Criar("Justificativa fictícia.")), CancellationToken.None),
            DateTimeOffset.UtcNow));
        await agenda.Contexto.SaveChangesAsync();
    }

    private Task<Result<SessaoDaBancaGravadaDto>> RegistrarAsync(TransacaoQueRetemBloqueios transacao, PresencaInformada registro) =>
        new ComandosDaAgendaNaTransacao(transacao, agenda).RegistrarPresencasAsync(pessoa.SessaoId, 1, null, registro);

    public async ValueTask DisposeAsync()
    {
        await motivos.DisposeAsync();
        await agenda.DisposeAsync();
    }
}
