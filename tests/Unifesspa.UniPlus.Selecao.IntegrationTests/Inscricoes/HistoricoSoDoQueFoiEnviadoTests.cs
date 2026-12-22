namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore.Diagnostics;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDoHistoricoDoEnvio;

/// <summary>Só o envio aceito entra no histórico (ADR-0141), e ele e o histórico são gravados juntos ou não são gravados.</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class HistoricoSoDoQueFoiEnviadoTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDoHistoricoDoEnvio _cenario = new(fixture);

    [Fact(DisplayName = "Salvar o rascunho e ter o envio recusado não registram nada")]
    public async Task RascunhoEEnvioRecusado_NaoRegistramNada()
    {
        InscricaoRequest pedido = await _cenario.PrepararAsync(nameof(RascunhoEEnvioRecusado_NaoRegistramNada));
        await using UniPlusDbContext db = _cenario.Cenario.CriarDbContext();
        string etag = (await _cenario.Cenario.RelerAsync(_cenario.ProcessoId)).Inscricao.ETag;
        (await _cenario.Cenario.SalvarAsync(db, _cenario.ProcessoId, pedido, etag)).IsSuccess.Should().BeTrue();

        Result<ReciboDaInscricaoDto> recusado = await _cenario.TentarEnviarAsync(db, pedido with { Aceites = [] });

        recusado.IsFailure.Should().BeTrue();
        (await _cenario.HistoricoAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "O reenvio recusado e o cancelamento não acrescentam nada ao histórico do envio")]
    public async Task ReenvioRecusadoECancelamento_ConservamOHistorico()
    {
        InscricaoRequest pedido = await _cenario.PrepararAsync(nameof(ReenvioRecusadoECancelamento_ConservamOHistorico));
        Inscricao inscricao = await _cenario.EnviarAsync(pedido);
        int registros = (await _cenario.HistoricoAsync(inscricao.Id)).Count;
        await using (UniPlusDbContext db = _cenario.Cenario.CriarDbContext())
        {
            (await _cenario.TentarEnviarAsync(db, Com(pedido, ("NOME_MAE", "Joana Drumond")) with { Aceites = [] })).IsFailure.Should().BeTrue();
        }

        await CancelarAsync(inscricao.Id);

        registros.Should().BePositive();
        (await _cenario.HistoricoAsync(inscricao.Id)).Should().HaveCount(registros);
    }

    private async Task CancelarAsync(Guid inscricaoId)
    {
        await using UniPlusDbContext db = _cenario.Cenario.CriarDbContext();
        InscricaoRepository repositorio = _cenario.Cenario.NovoRepositorioDeInscricao(db);
        Inscricao inscricao = (await repositorio.ObterPorIdAsync(inscricaoId))!;
        inscricao.Cancelar(null, "conta-fernanda-drumond", _cenario.UltimoEnvio, CenarioDaInscricaoGravada.PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
        await repositorio.AtualizarAsync(inscricao);
        await db.SaveChangesAsync();
    }

    [Fact(DisplayName = "Se o histórico não pode ser gravado, o reenvio inteiro é desfeito e o erro não traz as respostas")]
    public async Task Reenvio_FalhaNoHistorico_DesfazTudo()
    {
        InscricaoRequest pedido = await _cenario.PrepararAsync(nameof(Reenvio_FalhaNoHistorico_DesfazTudo));
        Inscricao enviada = await _cenario.EnviarAsync(pedido);
        int registros = (await _cenario.HistoricoAsync()).Count;
        await using UniPlusDbContext db = new CenarioDaInscricaoGravada(fixture).CriarDbContext(new FalhaAoGravarOHistorico());

        Func<Task> enviar = async () => await _cenario.TentarEnviarAsync(db, Com(pedido, ("NOME_MAE", "Joana Drumond"), ("RG_NUMERO", "998877665")));

        string erro = (await enviar.Should().ThrowAsync<Exception>()).Which.ToString();
        erro.Should().Contain(FalhaAoGravarOHistorico.Mensagem).And.NotContain("Joana").And.NotContain("998877665");
        (Inscricao atual, IReadOnlyList<ComprovanteInscricao> comprovantes) = await _cenario.Cenario.RelerAsync(_cenario.ProcessoId);
        atual.ETag.Should().Be(enviada.ETag);
        atual.Formulario.Preenchimento.Respostas["NOME_MAE"].GetString().Should().Be("Maria Drumond");
        comprovantes.Should().ContainSingle();
        (await _cenario.HistoricoAsync()).Should().HaveCount(registros);
    }

    private sealed class FalhaAoGravarOHistorico : DbCommandInterceptor
    {
        public const string Mensagem = "Falha simulada ao gravar o histórico.";

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default) =>
            command.CommandText.Contains("INSERT INTO selecao.historicos_das_respostas", StringComparison.Ordinal)
                ? throw new InvalidOperationException(Mensagem)
                : new(result);
    }

    [Fact(DisplayName = "De dois reenvios sobre a mesma revisão, só o que é gravado primeiro entra no histórico")]
    public async Task DoisReenviosDaMesmaRevisao_RegistramSoOPrimeiro()
    {
        InscricaoRequest pedido = await _cenario.PrepararAsync(nameof(DoisReenviosDaMesmaRevisao_RegistramSoOPrimeiro));
        Inscricao enviada = await _cenario.EnviarAsync(pedido);
        await using UniPlusDbContext segundo = _cenario.Cenario.CriarDbContext();

        Result<ReciboDaInscricaoDto> recusado = await _cenario.Cenario.EnviarAsync(segundo, _cenario.ProcessoId,
            Com(pedido, ("NOME_MAE", "Rita Drumond")), enviada.ETag, "00004079", ComOutroReenvioNoMeio(Com(pedido, ("NOME_MAE", "Joana Drumond"))));

        recusado.Error!.Code.Should().Be(InscricaoErrorCodes.ConflitoDeConcorrencia);
        segundo.ChangeTracker.Entries().Should().BeEmpty();
        (await _cenario.HistoricoAsync()).Where(static h => h.DadoCodigo == "NOME_MAE").Select(static h => h.ValorJson)
            .Should().Equal("\"Maria Drumond\"", "\"Joana Drumond\"");
    }

    // O comprovante é o último passo antes de gravar: ali o reenvio já leu a revisão e já montou o histórico dele.
    private IComprovanteDaInscricaoRepository ComOutroReenvioNoMeio(InscricaoRequest outro)
    {
        IComprovanteDaInscricaoRepository comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();
        comprovantes.AdicionarComprovanteAsync(Arg.Any<ComprovanteInscricao>(), Arg.Any<CancellationToken>()).Returns(async _ => await _cenario.EnviarAsync(outro));
        return comprovantes;
    }

    [Fact(DisplayName = "A inscrição enviada antes de haver histórico registra só o que o reenvio muda, e o comprovante anterior continua igual")]
    public async Task Reenvio_InscricaoSemHistorico_RegistraSoAMudanca()
    {
        InscricaoRequest pedido = await _cenario.PrepararAsync(nameof(Reenvio_InscricaoSemHistorico_RegistraSoAMudanca));
        Inscricao enviada = await _cenario.EnviarAsync(pedido);
        string comprovante = (await _cenario.Cenario.RelerAsync(_cenario.ProcessoId)).Comprovantes.Single().HashIntegridade;
        await ApagarHistoricoAsync(enviada.Id);

        await _cenario.EnviarAsync(Com(pedido, ("NOME_MAE", "Joana Drumond")));

        (await _cenario.HistoricoAsync()).Should().ContainSingle().Which.ValorJson.Should().Be("\"Joana Drumond\"");
        (await _cenario.Cenario.RelerAsync(_cenario.ProcessoId)).Comprovantes.Select(static c => c.HashIntegridade).Should().HaveCount(2).And.Contain(comprovante);
    }

    // A tabela só aceita inclusão; para reproduzir a inscrição sem histórico, a sessão desliga os gatilhos do banco de teste.
    private async Task ApagarHistoricoAsync(Guid inscricaoId)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("SET session_replication_role = replica; DELETE FROM selecao.historicos_das_respostas WHERE inscricao_id = @id; RESET session_replication_role;", conexao);
        comando.Parameters.AddWithValue("id", inscricaoId);
        (await comando.ExecuteNonQueryAsync()).Should().BePositive();
    }
}
