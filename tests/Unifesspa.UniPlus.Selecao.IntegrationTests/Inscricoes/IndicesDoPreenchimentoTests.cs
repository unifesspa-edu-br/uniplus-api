namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Npgsql;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class IndicesDoPreenchimentoTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDosIndicesDaInscricao _cenario = new(fixture);

    [Fact(DisplayName = "Aceites de ordem um em preenchimentos diferentes são aceitos")]
    public async Task Aceites_MesmaOrdemEmPreenchimentosDiferentes_BancoAceita()
    {
        await _cenario.GravarAsync();
        await _cenario.DuplicarAsync("preenchimentos_do_formulario", "'formulario_codigo', 'OUTRO_FORMULARIO'");
        await _cenario.DuplicarAsync("aceites_da_inscricao", "'preenchimento_id', (SELECT id FROM selecao.preenchimentos_do_formulario WHERE inscricao_id = @id AND id <> @preenchimento)");
    }

    [Fact(DisplayName = "Dois aceites da mesma ordem no preenchimento são recusados")]
    public async Task Aceites_MesmaOrdemNoMesmoPreenchimento_BancoRecusa()
    {
        await _cenario.GravarAsync();
        Func<Task> gravar = () => _cenario.DuplicarAsync("aceites_da_inscricao", "'ordem', 1");
        await ConferirIndiceAsync(gravar, "ux_aceites_da_inscricao_ordem");
    }

    [Theory(DisplayName = "Respostas e endereços do mesmo dado em recursos diferentes são aceitos")]
    [InlineData("respostas_da_inscricao", "codigo_do_dado = 'JUSTIFICATIVA'")]
    [InlineData("enderecos_da_inscricao", "codigo_do_dado = 'ENDERECO_RESIDENCIAL'")]
    public async Task Linhas_MesmoDadoEmRecursosDiferentes_BancoAceita(string tabela, string filtro)
    {
        await _cenario.GravarAsync();
        await _cenario.DuplicarAsync(tabela, "'recurso_id', gen_random_uuid()", filtro);
        await _cenario.DuplicarAsync(tabela, "'recurso_id', gen_random_uuid()", filtro);
    }

    [Theory(DisplayName = "Respostas e endereços do mesmo dado no mesmo recurso são recusados")]
    [InlineData("respostas_da_inscricao", "codigo_do_dado = 'JUSTIFICATIVA'", "ux_respostas_da_inscricao_valor")]
    [InlineData("enderecos_da_inscricao", "codigo_do_dado = 'ENDERECO_RESIDENCIAL'", "ux_enderecos_da_inscricao_dado")]
    public async Task Linhas_MesmoDadoNoMesmoRecurso_BancoRecusa(string tabela, string filtro, string indice)
    {
        await _cenario.GravarAsync();
        await _cenario.ExecutarAsync($"UPDATE selecao.{tabela} SET recurso_id = gen_random_uuid() WHERE inscricao_id = @id AND {filtro}");
        Func<Task> gravar = () => _cenario.DuplicarAsync(tabela, "'codigo_do_dado', codigo_do_dado", filtro);
        await ConferirIndiceAsync(gravar, indice);
    }

    [Fact(DisplayName = "Outro preenchimento de formulário com o mesmo código é recusado")]
    public async Task Preenchimentos_MesmoFormulario_BancoRecusa()
    {
        await _cenario.GravarAsync();
        Func<Task> gravar = () => _cenario.DuplicarAsync("preenchimentos_do_formulario", "'motivo', 'FORMULARIO'");
        await ConferirIndiceAsync(gravar, "ux_preenchimentos_do_formulario_formulario");
    }

    [Fact(DisplayName = "Outro preenchimento com o mesmo código e outro motivo é aceito")]
    public async Task Preenchimentos_MesmoFormularioOutroMotivo_BancoAceita()
    {
        await _cenario.GravarAsync();
        await _cenario.DuplicarAsync("preenchimentos_do_formulario", "'motivo', 'IMPORTACAO'");
    }

    [Fact(DisplayName = "Uma segunda correção pendente do preenchimento é recusada")]
    public async Task Alteracoes_MesmoPreenchimento_BancoRecusa()
    {
        await _cenario.GravarAsync();
        Func<Task> gravar = () => _cenario.DuplicarAsync("correcoes_pendentes_inscricao", "'preenchimento_id', @preenchimento");
        await ConferirIndiceAsync(gravar, "ux_correcoes_pendentes_inscricao_preenchimento");
    }

    [Fact(DisplayName = "Outro documento vigente da mesma exigência e pessoa é recusado")]
    public async Task Documentos_MesmaExigenciaEPessoa_BancoRecusa()
    {
        await _cenario.GravarAsync();
        Func<Task> gravar = () => _cenario.DuplicarAsync("apresentacoes_de_documento", "'membro_id', 'pessoa-1'");
        await ConferirIndiceAsync(gravar, "ux_apresentacoes_de_documento_vigente");
    }

    [Theory(DisplayName = "Documento da mesma exigência para outra pessoa ou recurso é aceito")]
    [InlineData("'membro_id', 'pessoa-2'")]
    [InlineData("'recurso_id', gen_random_uuid()")]
    public async Task Documentos_OutraPessoaOuRecurso_BancoAceita(string mudanca)
    {
        await _cenario.GravarAsync();
        await _cenario.DuplicarAsync("apresentacoes_de_documento", mudanca);
    }

    private static async Task ConferirIndiceAsync(Func<Task> gravar, string indice)
    {
        PostgresException erro = (await gravar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        erro.ConstraintName.Should().Be(indice);
    }
}
