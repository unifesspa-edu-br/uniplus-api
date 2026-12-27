namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ParecerDaBancaRestricoesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    // Cada comando inclui a cópia de uma linha válida com os campos informados trocados, para violar uma restrição de cada vez.
    private const string CopiarParecer = "INSERT INTO selecao.pareceres_da_banca SELECT (jsonb_populate_record(t, to_jsonb(t) || {1}::jsonb)).* FROM selecao.pareceres_da_banca t WHERE t.id = {0}";
    private const string CopiarItem = "INSERT INTO selecao.itens_do_parecer SELECT (jsonb_populate_record(t, to_jsonb(t) || {1}::jsonb)).* FROM selecao.itens_do_parecer t WHERE t.id = {0}";
    private const int BytesDeUmConteudoGrande = 256 * 1024;
    private const string CopiarDevolucao = "INSERT INTO selecao.devolucoes_da_avaliacao SELECT (jsonb_populate_record(t, to_jsonb(t) || {1}::jsonb)).* FROM selecao.devolucoes_da_avaliacao t WHERE t.id = {0}";

    [Theory]
    [InlineData("""{"numero":1,"parecer_substituido_id":null}""", "ux_pareceres_da_banca_avaliacao_numero")]
    [InlineData("""{"numero":3,"parecer_substituido_id":null}""", "ck_pareceres_da_banca_primeiro")]
    [InlineData("""{"numero":5,"parecer_substituido_id":"$vigente"}""", "ck_pareceres_da_banca_sequencia")]
    [InlineData("""{"numero":4,"parecer_substituido_id":"$vigente"}""", "ck_pareceres_da_banca_sequencia")]
    [InlineData("""{"numero":-2147483648,"parecer_substituido_id":"$vigente"}""", "ck_pareceres_da_banca_sequencia")]
    [InlineData("""{"numero":3,"parecer_substituido_id":"$aleatorio"}""", "ck_pareceres_da_banca_sequencia")]
    [InlineData("""{"numero":3,"parecer_substituido_id":"$vigente","conteudo_cifrado":"\\x"}""", "ck_pareceres_da_banca_cifra")]
    [InlineData("""{"numero":3,"parecer_substituido_id":"$vigente","marcacoes_cifradas":"\\x"}""", "ck_pareceres_da_banca_marcacoes_cifra")]
    [InlineData("""{"numero":3,"parecer_substituido_id":"$vigente","marcacoes_cifradas":"$acimaDasMarcacoes"}""", "ck_pareceres_da_banca_marcacoes_cifra")]
    [InlineData("""{"numero":3,"parecer_substituido_id":"$vigente","comprovantes_conferidos":[]}""", "ck_pareceres_da_banca_comprovantes")]
    [InlineData("""{"numero":3,"parecer_substituido_id":"$vigente","comprovantes_conferidos":[null]}""", "ck_pareceres_da_banca_comprovantes")]
    [InlineData("""{"numero":3,"parecer_substituido_id":"$vigente","atribuicao_id":"$aleatorio"}""", "fk_pareceres_da_banca_atribuicao")]
    [InlineData("""{"numero":3,"parecer_substituido_id":"$vigente","designacao_id":"$vice"}""", "fk_pareceres_da_banca_atribuicao")]
    [InlineData("""{"numero":3,"parecer_substituido_id":"$deOutraAvaliacao"}""", "fk_pareceres_da_banca_substituido")]
    [InlineData("""{"numero":3,"parecer_substituido_id":"$vigente","atribuicao_id":null}""", "ck_pareceres_da_banca_atribuicao_ou_votacao")]
    [InlineData("""{"numero":3,"parecer_substituido_id":"$vigente","votacao_id":"$aleatorio"}""", "ck_pareceres_da_banca_atribuicao_ou_votacao")]
    [InlineData("""{"numero":3,"parecer_substituido_id":"$vigente","atribuicao_id":null,"votacao_id":"$aleatorio"}""", "fk_pareceres_da_banca_votacao")]
    public async Task Incluir_ParecerInvalido_RecusaPelaRestricao(string troca, string restricao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Registros registros = await GravarAsync(cenario);

        await ConferirRecusaAsync(cenario, CopiarParecer, registros.Vigente.Id, registros.Trocar(troca), restricao);
    }

    [Theory]
    [InlineData("{}", "ux_itens_do_parecer_exigencia_ocorrencia")]
    [InlineData("""{"exigencia_id":"$aleatorio","conteudo_cifrado":"\\x"}""", "ck_itens_do_parecer_cifra")]
    [InlineData("""{"exigencia_id":"$aleatorio","comprovante_id":"$aleatorio"}""", "ck_itens_do_parecer_comprovante")]
    [InlineData("""{"exigencia_id":"$aleatorio","parecer_id":"$aleatorio"}""", "ck_itens_do_parecer_comprovante")]
    [InlineData("""{"exigencia_id":"$aleatorio","comprovante_id":"$comprovanteDeOutraInscricao"}""", "ck_itens_do_parecer_comprovante")]
    public async Task Incluir_ItemInvalido_RecusaPelaRestricao(string troca, string restricao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Registros registros = await GravarAsync(cenario);
        Guid semPessoaDaFamilia = registros.Vigente.Itens.Single(i => i.OcorrenciaId is null).Id;

        await ConferirRecusaAsync(cenario, CopiarItem, semPessoaDaFamilia, registros.Trocar(troca), restricao);
    }

    [Theory]
    [InlineData(CopiarParecer, """{"numero":3,"parecer_substituido_id":"$vigente","conteudo_cifrado":"$conteudoGrande"}""")]
    [InlineData(CopiarItem, """{"exigencia_id":"$aleatorio","conteudo_cifrado":"$conteudoGrande"}""")]
    public async Task Incluir_ConteudoCifradoGrande_Aceita(string comando, string troca)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Registros registros = await GravarAsync(cenario);
        Guid origem = comando == CopiarParecer ? registros.Vigente.Id : registros.Vigente.Itens.Single(i => i.OcorrenciaId is null).Id;

        (await cenario.Contexto.Database.ExecuteSqlRawAsync(comando, origem, registros.Trocar(troca))).Should().Be(1);
    }

    // A conferência na inclusão recusa antes; com ela desligada, numa transação desfeita, aparece a restrição que cada linha viola.
    [Theory]
    [InlineData("""{"numero":0,"parecer_substituido_id":"$vigente"}""", "ck_pareceres_da_banca_numero")]
    [InlineData("""{"numero":3,"parecer_substituido_id":"$novo"}""", "ck_pareceres_da_banca_substituido")]
    [InlineData("""{"numero":3}""", "ux_pareceres_da_banca_substituido")]
    public async Task Incluir_ParecerSemAConferenciaNaInclusao_RecusaPelaRestricao(string troca, string restricao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Registros registros = await GravarAsync(cenario);
        await using IDbContextTransaction desfeita = await cenario.Contexto.Database.BeginTransactionAsync();
        await cenario.Contexto.Database.ExecuteSqlRawAsync("ALTER TABLE selecao.pareceres_da_banca DISABLE TRIGGER verificar_sequencia_do_parecer");

        await ConferirRecusaAsync(cenario, CopiarParecer, registros.Vigente.Id, registros.Trocar(troca), restricao);
    }

    [Theory]
    [InlineData("""{"exigencia_id":"$aleatorio","comprovante_id":"$aleatorio"}""", "fk_itens_do_parecer_comprovante")]
    [InlineData("""{"exigencia_id":"$aleatorio","parecer_id":"$aleatorio"}""", "fk_itens_do_parecer_parecer")]
    public async Task Incluir_ItemSemAConferenciaNaInclusao_RecusaPeloVinculo(string troca, string restricao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Registros registros = await GravarAsync(cenario);
        await using IDbContextTransaction desfeita = await cenario.Contexto.Database.BeginTransactionAsync();
        await cenario.Contexto.Database.ExecuteSqlRawAsync(
            "ALTER TABLE selecao.itens_do_parecer DISABLE TRIGGER verificar_comprovante_do_item_do_parecer");

        await ConferirRecusaAsync(cenario, CopiarItem, registros.Vigente.Itens.First().Id, registros.Trocar(troca), restricao);
    }

    [Theory]
    [InlineData("{}", "ux_devolucoes_da_avaliacao_parecer")]
    [InlineData("""{"parecer_id":"$vigente","justificativa_cifrada":"\\x"}""", "ck_devolucoes_da_avaliacao_cifra")]
    [InlineData("""{"parecer_id":"$vigente","justificativa_cifrada":"$acimaDoTexto"}""", "ck_devolucoes_da_avaliacao_cifra")]
    [InlineData("""{"parecer_id":"$deOutraAvaliacao"}""", "fk_devolucoes_da_avaliacao_parecer")]
    [InlineData("""{"votacao_id":"$aleatorio"}""", "ck_devolucoes_da_avaliacao_parecer_ou_votacao")]
    [InlineData("""{"parecer_id":null}""", "ck_devolucoes_da_avaliacao_parecer_ou_votacao")]
    [InlineData("""{"parecer_id":null,"votacao_id":"$votacaoDeOutraAvaliacao"}""", "fk_devolucoes_da_avaliacao_votacao")]
    [InlineData("""{"parecer_id":null,"votacao_id":"$votacaoDevolvida"}""", "ux_devolucoes_da_avaliacao_votacao")]
    public async Task Incluir_DevolucaoInvalida_RecusaPelaRestricao(string troca, string restricao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Registros registros = await GravarAsync(cenario);

        await ConferirRecusaAsync(cenario, CopiarDevolucao, registros.DevolucaoId, registros.Trocar(troca), restricao);
    }

    [Fact]
    public async Task ParecerVigente_DeOutraAvaliacao_RecusaPeloVinculo()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Registros registros = await GravarAsync(cenario);

        await ConferirViolacaoAsync(() => ApontarParecerAsync(cenario, registros.Vigente.AvaliacaoId, registros.DeOutraAvaliacaoId),
            "fk_avaliacoes_da_convocacao_parecer_vigente");
    }

    [Fact]
    public async Task ParecerVigente_DeOutraDesignacao_RecusaPeloVinculo()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        ParecerDaBanca parecer = await cadastro.ConcluirEGravarAsync();
        await cadastro.DevolverEGravarAsync();
        cenario.Contexto.Add(cadastro.Avaliacao.Atribuir(cenario.VicePresidencia, CenarioDeDesignacaoParaAutorizacao.Presidente,
            TextoSensivelCifrado.Reidratar([1, 2, 3]), CadastroComParecerDeTeste.Instante).Value!);
        await cenario.Contexto.SaveChangesAsync();

        await ConferirViolacaoAsync(() => ApontarParecerAsync(cenario, cadastro.Avaliacao.Id, parecer.Id),
            "fk_avaliacoes_da_convocacao_parecer_vigente");
    }

    [Theory]
    [InlineData("pareceres_da_banca", "UPDATE selecao.pareceres_da_banca SET id = id")]
    [InlineData("pareceres_da_banca", "DELETE FROM selecao.pareceres_da_banca")]
    [InlineData("pareceres_da_banca", "TRUNCATE selecao.pareceres_da_banca CASCADE")]
    [InlineData("itens_do_parecer", "UPDATE selecao.itens_do_parecer SET id = id")]
    [InlineData("itens_do_parecer", "DELETE FROM selecao.itens_do_parecer")]
    [InlineData("itens_do_parecer", "TRUNCATE selecao.itens_do_parecer CASCADE")]
    [InlineData("devolucoes_da_avaliacao", "UPDATE selecao.devolucoes_da_avaliacao SET id = id")]
    [InlineData("devolucoes_da_avaliacao", "DELETE FROM selecao.devolucoes_da_avaliacao")]
    [InlineData("devolucoes_da_avaliacao", "TRUNCATE selecao.devolucoes_da_avaliacao")]
    public async Task Alterar_RegistroGravado_Recusa(string tabela, string sql)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await GravarAsync(cenario);

        // Desfeita no fim: se o gatilho falhar, a cascata não esvazia o que os outros casos usam.
        await using IDbContextTransaction transacao = await cenario.Contexto.Database.BeginTransactionAsync();
        PostgresException recusa = (await FluentActions.Awaiting(() => cenario.Contexto.Database.ExecuteSqlRawAsync(sql))
            .Should().ThrowAsync<PostgresException>()).Which;

        (recusa.SqlState, recusa.TableName).Should().Be(("23514", tabela));
    }

    /// <summary>Um cadastro concluído, devolvido e concluído de novo, e um segundo cadastro concluído duas vezes.</summary>
    private static async Task<Registros> GravarAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        ParecerDaBanca primeiro = await cadastro.ConcluirEGravarAsync();
        DevolucaoDaAvaliacao devolucao = await cadastro.DevolverEGravarAsync();
        ParecerDaBanca vigente = await cadastro.ConcluirEGravarAsync(primeiro);
        CadastroComParecerDeTeste outro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        ParecerDaBanca deOutraAvaliacao = await ConcluirDuasVezesAsync(outro);
        VotacoesGravadas votacoes = new(await GravarVotacaoAsync(cenario, cadastro), await GravarVotacaoAsync(cenario, outro));
        await DevolverVotacaoAsync(cenario, devolucao.Id, votacoes.Devolvida);
        return new(vigente, devolucao.Id, deOutraAvaliacao.Id, cenario.VicePresidencia.Id, outro.ComprovanteId, votacoes);
    }

    // As restrições não leem o resultado da votação; bytes quaisquer servem.
    private static async Task<Guid> GravarVotacaoAsync(CenarioDeDesignacaoParaAutorizacao cenario, CadastroComParecerDeTeste cadastro)
    {
        Guid id = Guid.CreateVersion7();
        byte[] resultado = [1, 2, 3];
        await cenario.Contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.votacoes_da_avaliacao (id, avaliacao_id, numero, resultado_cifrado, encerrada_em)
            VALUES ({id}, {cadastro.Avaliacao.Id}, 1, {resultado}, now())
            """);
        return id;
    }

    private static Task<int> DevolverVotacaoAsync(CenarioDeDesignacaoParaAutorizacao cenario, Guid modelo, Guid votacao) =>
        cenario.Contexto.Database.ExecuteSqlRawAsync(CopiarDevolucao, modelo,
            $$"""{"id":"{{Guid.CreateVersion7()}}","parecer_id":null,"votacao_id":"{{votacao}}"}""");

    // O número 2 permite que o parecer de outra avaliação passe pela sequência e chegue à chave estrangeira.
    private static async Task<ParecerDaBanca> ConcluirDuasVezesAsync(CadastroComParecerDeTeste cadastro) =>
        await cadastro.ConcluirEGravarAsync(await cadastro.ConcluirEGravarAsync());

    private static Task<int> ApontarParecerAsync(CenarioDeDesignacaoParaAutorizacao cenario, Guid avaliacao, Guid parecer) =>
        cenario.Contexto.Database.ExecuteSqlAsync(
            $"UPDATE selecao.avaliacoes_da_convocacao SET parecer_vigente_id = {parecer} WHERE id = {avaliacao}");

    private static Task ConferirRecusaAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, string comando, Guid origem, string troca, string restricao) =>
        ConferirViolacaoAsync(() => cenario.Contexto.Database.ExecuteSqlRawAsync(comando, origem, troca), restricao);

    private static async Task ConferirViolacaoAsync(Func<Task<int>> operacao, string restricao) =>
        (await operacao.Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be(restricao);

    /// <summary>Uma votação já devolvida do primeiro cadastro e uma votação do segundo.</summary>
    private sealed record VotacoesGravadas(Guid Devolvida, Guid DeOutraAvaliacao);

    private sealed record Registros(ParecerDaBanca Vigente, Guid DevolucaoId, Guid DeOutraAvaliacaoId, Guid ViceId,
        Guid ComprovanteDeOutraInscricaoId, VotacoesGravadas Votacoes)
    {
        /// <summary>Preenche os marcadores da troca e dá à cópia um identificador novo.</summary>
        internal string Trocar(string troca)
        {
            string novo = Guid.CreateVersion7().ToString();
            string campos = troca[1..^1];
            string comIdentificador = campos.Length == 0 ? $$"""{"id":"{{novo}}"}""" : $$"""{"id":"{{novo}}",{{campos}}}""";
            return Preencher(comIdentificador.Replace("$novo", novo, StringComparison.Ordinal));
        }

        private string Preencher(string troca) => troca
            .Replace("$vigente", Vigente.Id.ToString(), StringComparison.Ordinal)
            .Replace("$votacaoDevolvida", Votacoes.Devolvida.ToString(), StringComparison.Ordinal)
            .Replace("$votacaoDeOutraAvaliacao", Votacoes.DeOutraAvaliacao.ToString(), StringComparison.Ordinal)
            .Replace("$deOutraAvaliacao", DeOutraAvaliacaoId.ToString(), StringComparison.Ordinal)
            .Replace("$comprovanteDeOutraInscricao", ComprovanteDeOutraInscricaoId.ToString(), StringComparison.Ordinal)
            .Replace("$vice", ViceId.ToString(), StringComparison.Ordinal)
            .Replace("$aleatorio", Guid.CreateVersion7().ToString(), StringComparison.Ordinal)
            .Replace("$conteudoGrande", Bytes(BytesDeUmConteudoGrande), StringComparison.Ordinal)
            .Replace("$acimaDasMarcacoes", Bytes(ConteudoCifradoDasMarcacoes.TamanhoMaximoEmBytes + 1), StringComparison.Ordinal)
            .Replace("$acimaDoTexto", Bytes(TextoSensivelCifrado.TamanhoMaximoEmBytes + 1), StringComparison.Ordinal);

        // A barra é dobrada porque o valor entra num texto JSON.
        private static string Bytes(int quantidade) => @"\\x" + new string('0', quantidade * 2);
    }
}
