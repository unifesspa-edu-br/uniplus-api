namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

/// <summary>
/// Um julgamento com proposta, rastreado por um contexto sem banco. O EF liga ao julgamento o voto, a votação e a decisão que
/// entram no contexto, como faz ao lê-los.
/// </summary>
internal sealed class JulgamentoSemBanco : IDisposable
{
    internal static readonly DateTimeOffset Instante = new(2026, 1, 2, 12, 0, 0, TimeSpan.Zero);
    internal static readonly Guid Banca = Guid.CreateVersion7();
    private static readonly PessoaDaBanca Pessoa = new("emissor", "conta-de-teste");

    private readonly ServiceProvider _provedor = new ServiceCollection().AddLogging()
        .AddUniPlusEncryption(configure: static opcoes => opcoes.LocalKey = Convert.ToBase64String(new byte[32])).BuildServiceProvider();

    internal JulgamentoSemBanco(TipoMotivoDeDecisao tipo)
    {
        Julgamento = JulgamentoDeRecurso.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(),
            DecisaoContestada.Criar(LugarDaDecisao.DaFase(Guid.CreateVersion7()), tipo, null, null), Instante);
        Julgamento.Encaminhar(Banca, Guid.CreateVersion7(), Instante);
        Proposta = Julgamento.Propor(Presidencia).Value!;
        Repositorio = new(Contexto, Cifra, Indice);
    }

    /// <summary>De quem registra a proposta, ela guarda a pessoa e o instante; a banca e a regra não entram.</summary>
    internal static AtuacaoNoJulgamento Presidencia => new(
        new(Pessoa, LugaresDaBanca.Em(new(Banca, [], []), Instante), Regra(), Instante), new(Instante, DocumentosPorConcluir: 0));

    internal UniPlusDbContext Contexto { get; } = ModeloDaSelecao.ContextoSemBanco();
    internal JulgamentosDeRecursoRepository Repositorio { get; }
    internal JulgamentoDeRecurso Julgamento { get; }
    internal PropostaDoJulgamento Proposta { get; }

    internal IUniPlusEncryptionService Cifra => _provedor.GetRequiredService<IUniPlusEncryptionService>();
    internal IUniPlusBlindIndexService Indice => _provedor.GetRequiredService<IUniPlusBlindIndexService>();

    public void Dispose()
    {
        Contexto.Dispose();
        _provedor.Dispose();
    }

    internal VotoDoJulgamento Votar(SentidoDoMotivo? sentido, int numeroNoLugar = 1) => Incluir(VotoDoJulgamento.Criar(
        Proposta.Id, new(new(Guid.CreateVersion7(), Guid.CreateVersion7(), FuncaoNaBanca.Integrante), numeroNoLugar, sentido, Pessoa, Instante)));

    internal VotacaoDoJulgamento Encerrar(SentidoDoMotivo sentido, int favoraveis, int desfavoraveis) => Incluir(
        VotacaoDoJulgamento.Criar(
            Proposta.Id, new(sentido, favoraveis, desfavoraveis), ausentes: 0, Pessoa, Instante));

    internal DecisaoDeRecurso Decidir(Guid motivoId, Guid? atoQueAtendeuId = null, IReadOnlyList<string>? itens = null) =>
        Incluir(DecisaoDeRecurso.Criar(Julgamento.Id, Proposta.Votacao!, Conteudo(motivoId, itens), Pessoa, Instante, atoQueAtendeuId));

    /// <summary>Um julgamento com voto, votação e decisão, já com a forma de gravação.</summary>
    internal static async Task<JulgamentoSemBanco> DecididoAsync(
        TipoMotivoDeDecisao tipo, SentidoDoMotivo sentido = SentidoDoMotivo.Favoravel, Guid? motivoId = null, Guid? atoQueAtendeuId = null,
        IReadOnlyList<string>? itens = null)
    {
        JulgamentoSemBanco teste = new(tipo);
        await teste.Repositorio.AdicionarAsync(teste.Julgamento);
        teste.Votar(sentido);
        teste.Encerrar(sentido, 2, 1);
        teste.Decidir(motivoId ?? Guid.CreateVersion7(), atoQueAtendeuId, itens);
        await teste.Repositorio.PrepararGravacaoAsync(teste.Julgamento);
        return teste;
    }

    /// <summary>
    /// O julgamento só com o que as colunas guardam, como o EF o monta ao ler: nada do que está apenas na memória vem junto.
    /// </summary>
    internal JulgamentoDeRecurso Reler(
        UniPlusDbContext outroContexto, Action<PropertyValues>? mudarVoto = null, Action<PropertyValues>? mudarDecisao = null)
    {
        foreach (EntityEntry linha in Contexto.ChangeTracker.Entries().ToArray())
        {
            PropertyValues colunas = linha.CurrentValues.Clone();
            if (linha.Entity is VotoDoJulgamento) { mudarVoto?.Invoke(colunas); }
            if (linha.Entity is DecisaoDeRecurso) { mudarDecisao?.Invoke(colunas); }
            outroContexto.Entry(colunas.ToObject()).State = EntityState.Unchanged;
        }

        return outroContexto.ChangeTracker.Entries<JulgamentoDeRecurso>().Single().Entity;
    }

    private static RegraDeDeliberacao Regra() => RegraDeDeliberacao.Criar(new(
        ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), Integrantes: 3, Suplentes: 0,
        new(2, CriterioDeVotacao.MaioriaSimples.Codigo(), DesempateDaVotacao.VotoDaPresidencia.Codigo(), EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(), null),
        TemVicePresidente: true)).Value!;

    private static ConteudoDaDecisaoDeRecurso Conteudo(Guid motivoId, IReadOnlyList<string>? itens) =>
        new(motivoId, TextoSensivelCifrado.Reidratar([1]), ItensDoEditalDescumpridos.Criar(itens, "itensDoEdital").Value!);

    private TRegistro Incluir<TRegistro>(TRegistro registro)
        where TRegistro : class
    {
        Contexto.Add(registro);
        return registro;
    }
}
