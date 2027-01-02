namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessoComHabilitacaoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada.PareceresDaChamadaDeTeste;

/// <summary>A avaliação que a banca conclui por votação: dois votos desfavoráveis, a votação encerrada e o parecer.</summary>
internal sealed class VotacaoDaChamadaDeTeste(UniPlusDbContext db, ICifradorDoParecer cifrador, DesignacaoNaBanca avaliadora, Guid motivoId)
{
    internal async Task RegistrarAsync(AvaliacaoDaConvocacao avaliacao, DesignacaoNaBanca presidencia, Guid comprovante, string itemDoEdital)
    {
        VotoDaAvaliacao primeiro = await CriarVotoAsync(avaliacao.Id, presidencia, 1, TextoDoPrimeiroVoto, comprovante);
        VotoDaAvaliacao segundo = await CriarVotoAsync(avaliacao.Id, avaliadora, 2, TextoDoSegundoVoto, comprovante);
        VotacaoDaAvaliacao votacao = VotacaoDaAvaliacao.Criar(avaliacao.Id, 1,
            new(new(SentidoDoMotivo.Desfavoravel, 0, 2), FormaDoResultado.Unanimidade),
            [(new(presidencia.Id, presidencia.Id, InicioDoEnvio, FimDoEnvio), true),
             (new(avaliadora.Id, avaliadora.Id, InicioDoEnvio, FimDoEnvio), true)], null, FimDoEnvio);
        await new VotacoesDaAvaliacaoRepository(db, cifrador).AdicionarAsync(new VotoRegistrado([primeiro, segundo], votacao), CancellationToken.None);
        ParecerFinalInformado informado = new(motivoId, TextoFinalDaVotacao, [itemDoEdital]);
        ParecerEmClaro claro = informado.EmClaro([new(motivoId, SentidoDoMotivo.Desfavoravel)], SentidoDoMotivo.Desfavoravel);
        ParecerFinalPreparado preparado = new(claro, await cifrador.CifrarAsync(claro, CancellationToken.None));
        db.Add(avaliacao.ConcluirPelaVotacao(votacao, presidencia, preparado, [comprovante], null, FimDoEnvio));
    }

    private async Task<VotoDaAvaliacao> CriarVotoAsync(Guid avaliacaoId, DesignacaoNaBanca designacao, int numero, string texto, Guid comprovante)
    {
        Guid id = Guid.CreateVersion7();
        string marcacao = numero == 1 ? MarcacaoDoPrimeiroVoto : MarcacaoDoSegundoVoto;
        VotoEmClaro claro = new(new(id, SentidoDoMotivo.Desfavoravel, texto),
            new(id, null, [new(marcacao, RespostaDaConferencia.NaoAtendido)]), [comprovante]);
        VotoPreparado preparado = await cifrador.CifrarAsync(claro, CancellationToken.None);
        return VotoDaAvaliacao.Criar(avaliacaoId, 1, numero,
            new(new(designacao.Id, designacao.Id, designacao.FuncaoNaBanca), 1, SentidoDoMotivo.Desfavoravel, designacao.Pessoa, FimDoEnvio), preparado);
    }
}
