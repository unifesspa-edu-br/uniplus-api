namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Uma inscrição enviada e um prazo de recurso aberto no mesmo processo, para gravar recursos pelo repositório.</summary>
internal sealed class CenarioDoRecursoGravado
{
    internal const string Texto = "Peço a revisão da nota de redação usada no cálculo.";

    private readonly InscricaoDbFixture _fixture;
    private readonly CenarioDasPublicacoesComContexto _processo;

    private CenarioDoRecursoGravado(
        InscricaoDbFixture fixture, CenarioDasPublicacoesComContexto processo, PrazoDeRecurso prazo, InscricaoDoRecurso inscricao)
    {
        _fixture = fixture;
        _processo = processo;
        Prazo = prazo;
        Inscricao = inscricao;
    }

    internal PrazoDeRecurso Prazo { get; }

    internal InscricaoDoRecurso Inscricao { get; }

    internal static DecisaoContestada Classificacao { get; } = DaFase(TipoMotivoDeDecisao.Classificacao);

    internal static DecisaoContestada Homologacao { get; } = DaFase(TipoMotivoDeDecisao.HomologacaoDasInscricoes);

    private DateTimeOffset Agora => Prazo.InicioDaContagem.AddMinutes(1);

    internal static async Task<CenarioDoRecursoGravado> CriarAsync(InscricaoDbFixture fixture)
    {
        CenarioDasPublicacoesComContexto processo = new();
        await using (NpgsqlConnection conexao = await AbrirAsync(fixture)) { await processo.PrepararSemBancaAsync(conexao); }
        return await NoProcessoAsync(fixture, processo, PersonasDeTeste.FernandaDrumond);
    }

    /// <summary>A inscrição da pessoa em um processo já gravado, com um prazo de recurso aberto pela versão informada nele.</summary>
    internal static async Task<CenarioDoRecursoGravado> NoProcessoAsync(InscricaoDbFixture fixture, CenarioDasPublicacoesComContexto processo, Cpf pessoa) =>
        new(fixture, processo, await PrazoAbertoAsync(fixture, processo), await InscreverAsync(fixture, processo.Processo, pessoa));

    /// <summary>O mesmo prazo de recurso, com a inscrição de outra pessoa.</summary>
    internal async Task<CenarioDoRecursoGravado> ComOutraPessoaAsync(Cpf pessoa) =>
        new(_fixture, _processo, Prazo, await InscreverAsync(_fixture, _processo.Processo, pessoa));

    private static async Task<InscricaoDoRecurso> InscreverAsync(InscricaoDbFixture fixture, Guid processoId, Cpf pessoa)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(pessoa, processoId, conta: $"conta-{Guid.NewGuid():N}");
        string numero = Guid.NewGuid().ToString("N")[..12];
        ComprovanteInscricao comprovante = CenarioDaInscricaoGravada.Enviar(inscricao, numero).ValorEsperado();
        await new CenarioDaInscricaoGravada(fixture).GravarAsync(inscricao, comprovante);

        return new(inscricao.Id, numero, comprovante.Id);
    }

    /// <summary>A mesma inscrição, com outro prazo de recurso aberto no processo.</summary>
    internal async Task<CenarioDoRecursoGravado> EmOutroPrazoAsync() =>
        new(_fixture, _processo, await PrazoAbertoAsync(_fixture, _processo), Inscricao);

    internal static EnvioDoRecurso Envio(string texto = Texto, params DecisaoContestada[] decisoes) => new(
        decisoes.Length > 0 ? decisoes : [Classificacao],
        ConteudoDoRecurso.Criar(
            new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["JUSTIFICATIVA"] = JsonSerializer.SerializeToElement(texto) },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal), []));

    internal UniPlusDbContext CriarContexto() => _fixture.CreateDbContext();

    internal RecursosApresentadosRepository Repositorio(UniPlusDbContext contexto) => new(contexto, _fixture.Encryption, _fixture.BlindIndex);

    internal RecursoApresentado Novo(EnvioDoRecurso? envio = null) =>
        RecursoApresentado.Criar(Prazo, Inscricao, envio ?? Envio(), Agora);

    internal VersaoDoRecurso Alterar(RecursoApresentado recurso, EnvioDoRecurso envio) =>
        recurso.Alterar(Prazo, Inscricao.Numero, envio, Agora.AddMinutes(1)).Value!;

    internal async Task<RecursoApresentado> GravarAsync(EnvioDoRecurso? envio = null)
    {
        RecursoApresentado recurso = Novo(envio);
        await using UniPlusDbContext contexto = CriarContexto();
        await Repositorio(contexto).AdicionarAsync(recurso);
        await contexto.SaveChangesAsync();

        return recurso;
    }

    internal async Task AcrescentarVersaoAsync(RecursoApresentado recurso, EnvioDoRecurso envio)
    {
        VersaoDoRecurso versao = Alterar(recurso, envio);
        await using UniPlusDbContext contexto = CriarContexto();
        await Repositorio(contexto).AcrescentarVersaoAsync(recurso, versao);
        await contexto.SaveChangesAsync();
    }

    internal async Task<RecursoApresentado> LerAsync()
    {
        await using UniPlusDbContext contexto = CriarContexto();
        return (await Repositorio(contexto).ObterAsync(Inscricao.Id, Prazo.Id))!;
    }

    /// <summary>Grava uma banca no processo, para o encaminhamento poder apontar para ela.</summary>
    internal async Task<Guid> GravarBancaAsync()
    {
        Guid banca = Guid.CreateVersion7();
        await ExecutarAsync(_processo.InserirBancaRetirada(banca));
        return banca;
    }

    internal async Task ExecutarAsync(string sql)
    {
        await using NpgsqlConnection conexao = await AbrirAsync(_fixture);
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, sql);
    }

    // Em transação que nunca é confirmada: se a proteção falhar, o comando não altera nem esvazia o banco dos outros casos.
    internal async Task<PostgresException> RecusaAsync(string sql)
    {
        await using NpgsqlConnection conexao = await AbrirAsync(_fixture);
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        Func<Task> executar = () => CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, sql);
        return (await executar.Should().ThrowAsync<PostgresException>()).Which;
    }

    private static DecisaoContestada DaFase(TipoMotivoDeDecisao tipo) =>
        DecisaoContestada.Criar(LugarDaDecisao.DaFase(Guid.CreateVersion7()), tipo, alvo: null, chamadaId: null);

    private static async Task<PrazoDeRecurso> PrazoAbertoAsync(InscricaoDbFixture fixture, CenarioDasPublicacoesComContexto processo)
    {
        Guid ato = Guid.NewGuid();
        await using NpgsqlConnection conexao = await AbrirAsync(fixture);
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, processo.InserirAto(ato) + $"""
            INSERT INTO selecao.prazos_de_recurso
                (id, processo_seletivo_id, ato_id, versao_configuracao_id, inicio_da_admissao, inicio_da_contagem, fim_exclusivo)
            VALUES ('{Guid.NewGuid()}', '{processo.Processo}', '{ato}', '{processo.Versao}', now(), now(), now() + interval '2 days');
            """);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        return await contexto.PrazosDeRecurso.AsNoTracking().SingleAsync(prazo => prazo.AtoId == ato);
    }

    private static async Task<NpgsqlConnection> AbrirAsync(InscricaoDbFixture fixture)
    {
        NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        return conexao;
    }
}
