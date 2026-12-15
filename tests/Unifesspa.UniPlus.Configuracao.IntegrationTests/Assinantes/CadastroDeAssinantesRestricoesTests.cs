namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Configurations;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

/// <summary>
/// Unicidade, concorrência e restrições da tabela do cadastro de assinantes, contra Postgres real (ADR-0193).
/// </summary>
[Collection(ConfiguracaoDbCollection.Name)]
public sealed class CadastroDeAssinantesRestricoesTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly ConfiguracaoDbFixture _fixture;

    public CadastroDeAssinantesRestricoesTests(ConfiguracaoDbFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => RegistrosDeAssinanteDeTeste.ApagarTudoAsync(_fixture.ConnectionString);

    public Task DisposeAsync() => RegistrosDeAssinanteDeTeste.ApagarTudoAsync(_fixture.ConnectionString);

    [Fact(DisplayName = "Dois cadastros com o mesmo índice cego do CPF não coexistem")]
    public async Task IndiceCegoDoCpf_Repetido_ViolaOIndiceUnico()
    {
        await GravarAsync(RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 7));

        await DeveViolarAsync(RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 7), "23505", CadastroDeAssinanteRecordConfiguration.IndiceUnicoDoCpf);
    }

    [Fact(DisplayName = "Cadastro removido libera o CPF para novo cadastro")]
    public async Task IndiceCegoDoCpf_DeRemovido_PodeSerReutilizado()
    {
        CadastroDeAssinanteRecord removido = RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 8);
        removido.MarkAsDeleted("teste", Instante);
        await GravarAsync(removido);

        await GravarAsync(RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 8));

        await using UniPlusDbContext leitura = _fixture.CreateDbContext(userId: null);
        (await leitura.CadastroDeAssinantes.CountAsync(r => r.CpfIndiceCego == new byte[] { 8 })).Should().Be(1);
    }

    [Fact(DisplayName = "Cadastro inativo continua ocupando o CPF")]
    public async Task IndiceCegoDoCpf_DeInativo_ContinuaOcupado()
    {
        await GravarAsync(RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 9, situacao: RegistrosDeAssinanteDeTeste.Inativa));

        await DeveViolarAsync(RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 9), "23505", CadastroDeAssinanteRecordConfiguration.IndiceUnicoDoCpf);
    }

    [Fact(DisplayName = "Dois cadastros simultâneos do mesmo CPF gravam um só")]
    public async Task IndiceCegoDoCpf_CorridaDeDoisCadastros_GravaUmSo()
    {
        Task<bool>[] tentativas = [TentarGravarAsync(RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 10)), TentarGravarAsync(RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 10))];

        bool[] resultados = await Task.WhenAll(tentativas);

        resultados.Count(gravou => gravou).Should().Be(1);
    }

    [Fact(DisplayName = "A referência do convite não se repete")]
    public async Task ReferenciaDoConvite_Repetida_ViolaOIndiceUnico()
    {
        CadastroDeAssinanteRecord primeiro = RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 11);
        await GravarAsync(primeiro);
        CadastroDeAssinanteRecord segundo = RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 12);
        segundo.ReferenciaDoConvite = primeiro.ReferenciaDoConvite;

        await DeveViolarAsync(segundo, "23505", CadastroDeAssinanteRecordConfiguration.IndiceUnicoDaReferenciaDoConvite);
    }

    [Fact(DisplayName = "A mesma conta não vale para dois cadastros")]
    public async Task Conta_Repetida_ViolaOIndiceUnico()
    {
        await GravarAsync(RegistrosDeAssinanteDeTeste.ComAceite(13, "emissor-a", "conta-1", Instante));

        await DeveViolarAsync(
            RegistrosDeAssinanteDeTeste.ComAceite(14, "emissor-a", "conta-1", Instante),
            "23505",
            CadastroDeAssinanteRecordConfiguration.IndiceUnicoDaConta);
    }

    [Fact(DisplayName = "Código de conta igual em emissores diferentes são contas diferentes")]
    public async Task Conta_MesmoCodigoEmOutroEmissor_Coexiste()
    {
        await GravarAsync(RegistrosDeAssinanteDeTeste.ComAceite(15, "emissor-a", "conta-2", Instante));

        Func<Task> act = () => GravarAsync(RegistrosDeAssinanteDeTeste.ComAceite(16, "emissor-b", "conta-2", Instante));

        await act.Should().NotThrowAsync();
    }

    [Fact(DisplayName = "Vários cadastros sem conta vinculada coexistem")]
    public async Task Conta_Nula_NaoEntraNoIndiceUnico()
    {
        await GravarAsync(RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 17));

        Func<Task> act = () => GravarAsync(RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 18));

        await act.Should().NotThrowAsync();
    }

    [Fact(DisplayName = "A segunda alteração concorrente do mesmo cadastro é recusada pela versão da linha")]
    public async Task Xmin_SegundaAlteracaoConcorrente_LancaConcorrencia()
    {
        CadastroDeAssinanteRecord gravado = RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 19);
        await GravarAsync(gravado);
        await using UniPlusDbContext primeiro = _fixture.CreateDbContext(userId: "admin-a");
        await using UniPlusDbContext segundo = _fixture.CreateDbContext(userId: "admin-b");
        CadastroDeAssinanteRecord copiaDoPrimeiro = await primeiro.CadastroDeAssinantes.SingleAsync(r => r.Id == gravado.Id);
        CadastroDeAssinanteRecord copiaDoSegundo = await segundo.CadastroDeAssinantes.SingleAsync(r => r.Id == gravado.Id);
        copiaDoPrimeiro.Nome = "Primeira alteração";
        copiaDoSegundo.Nome = "Segunda alteração";
        await primeiro.SaveChangesAsync();

        Func<Task> act = () => segundo.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    [Theory(DisplayName = "A tabela recusa linha que descumpre uma restrição de aceite ou de situação")]
    [InlineData("conta_emissor_sem_codigo", "ck_cadastros_de_assinantes_conta_completa")]
    [InlineData("primeiro_aceite_sem_conta", "ck_cadastros_de_assinantes_primeiro_aceite_com_conta")]
    [InlineData("ultimo_aceite_sem_primeiro", "ck_cadastros_de_assinantes_ultimo_aceite_com_primeiro")]
    [InlineData("confirmada_maior_que_a_atual", "ck_cadastros_de_assinantes_revisao_confirmada")]
    [InlineData("confirmada_sem_primeiro_aceite", "ck_cadastros_de_assinantes_revisao_confirmada")]
    [InlineData("situacao_fora_do_vocabulario", "ck_cadastros_de_assinantes_situacao")]
    [InlineData("removido_depois_de_aceitar", "ck_cadastros_de_assinantes_remocao_sem_aceite")]
    public async Task Restricoes_LinhaInvalida_ViolaOCheck(string caso, string restricao)
    {
        CadastroDeAssinanteRecord invalido = LinhaInvalida(caso);

        await DeveViolarAsync(invalido, "23514", restricao);
    }

    private static CadastroDeAssinanteRecord LinhaInvalida(string caso)
    {
        CadastroDeAssinanteRecord r = RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 40);
        switch (caso)
        {
            case "conta_emissor_sem_codigo": r.ContaEmissor = "emissor-a"; break;
            case "primeiro_aceite_sem_conta": r.PrimeiroAceiteEm = Instante; break;
            case "ultimo_aceite_sem_primeiro": r.UltimoAceiteEm = Instante; break;
            case "confirmada_maior_que_a_atual": r.RevisaoConfirmada = r.RevisaoDoAceite + 1; break;
            case "confirmada_sem_primeiro_aceite": r.RevisaoConfirmada = r.RevisaoDoAceite; break;
            case "situacao_fora_do_vocabulario": r.Situacao = 3; break;
            default: r = RemovidoDepoisDeAceitar(); break;
        }

        return r;
    }

    private static CadastroDeAssinanteRecord RemovidoDepoisDeAceitar()
    {
        CadastroDeAssinanteRecord r = RegistrosDeAssinanteDeTeste.ComAceite(41, "emissor-a", "conta-3", Instante);
        r.MarkAsDeleted("teste", Instante);
        return r;
    }

    private async Task GravarAsync(CadastroDeAssinanteRecord registro)
    {
        await using UniPlusDbContext contexto = _fixture.CreateDbContext(userId: "admin-a");
        contexto.CadastroDeAssinantes.Add(registro);
        await contexto.SaveChangesAsync();
    }

    private async Task<bool> TentarGravarAsync(CadastroDeAssinanteRecord registro)
    {
        try
        {
            await GravarAsync(registro);
            return true;
        }
        catch (DbUpdateException excecao) when (excecao.InnerException is PostgresException { SqlState: "23505" })
        {
            return false;
        }
    }

    private async Task DeveViolarAsync(CadastroDeAssinanteRecord registro, string estadoSql, string restricao)
    {
        Func<Task> act = () => GravarAsync(registro);

        DbUpdateException excecao = (await act.Should().ThrowAsync<DbUpdateException>()).Which;
        PostgresException pg = excecao.InnerException.Should().BeOfType<PostgresException>().Which;
        pg.SqlState.Should().Be(estadoSql);
        pg.ConstraintName.Should().Be(restricao);
    }
}
