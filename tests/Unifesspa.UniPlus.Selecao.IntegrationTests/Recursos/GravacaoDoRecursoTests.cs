namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Text;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

/// <summary>O recurso volta do banco como foi enviado, e o texto da pessoa só existe cifrado, preso à versão dele.</summary>
[Trait("Category", "Integration")]
public sealed class GravacaoDoRecursoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    private const string OutroTexto = "Peço também a revisão do peso da prova de matemática.";

    [Fact(DisplayName = "O recurso alterado volta com as duas versões, o conteúdo de cada uma e o código de verificação que confere")]
    public async Task RecursoAlterado_VoltaComoFoiEnviado()
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        await cenario.GravarAsync();
        DocumentoNoRecurso documento = new(Guid.CreateVersion7(), Guid.CreateVersion7(), OcorrenciaId: null, "Laudo", HashSha256: null);
        EnvioDoRecurso alteracao = ContraAsDuasDecisoesCom(documento);

        await AcrescentarAsync(cenario, await cenario.LerAsync(), alteracao);

        RecursoApresentado lido = await cenario.LerAsync();
        lido.Versoes.OrderBy(static versao => versao.Numero).Select(static versao => versao.Conteudo)
            .Should().Equal(CenarioDoRecursoGravado.Envio().Conteudo, alteracao.Conteudo);
        lido.VersaoAtual.Conteudo.Documentos.Should().Equal(documento);
        lido.DecisoesNaVersao(1).Should().Equal(CenarioDoRecursoGravado.Classificacao);
        lido.DecisoesAtuais().Should().BeEquivalentTo([CenarioDoRecursoGravado.Classificacao, CenarioDoRecursoGravado.Homologacao]);
        lido.Versoes.Should().OnlyContain(versao => lido.IntegridadeConfere(versao, cenario.Inscricao.Numero));
    }

    private static EnvioDoRecurso ContraAsDuasDecisoesCom(DocumentoNoRecurso documento)
    {
        EnvioDoRecurso semDocumento = CenarioDoRecursoGravado.Envio(OutroTexto, CenarioDoRecursoGravado.Classificacao, CenarioDoRecursoGravado.Homologacao);

        return semDocumento with { Conteudo = semDocumento.Conteudo.ComDocumentos([documento]) };
    }

    [Fact(DisplayName = "A lista da inscrição traz o recurso com o conteúdo decifrado")]
    public async Task ListarDaInscricao_TrazOConteudo()
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        RecursoApresentado gravado = await cenario.GravarAsync();
        await using UniPlusDbContext contexto = cenario.CriarContexto();

        IReadOnlyList<RecursoApresentado> recursos = await cenario.Repositorio(contexto).ListarDaInscricaoAsync(cenario.Inscricao.Id);

        RecursoApresentado recurso = recursos.Should().ContainSingle().Subject;
        recurso.Id.Should().Be(gravado.Id);
        recurso.VersaoAtual.Conteudo.Should().Be(gravado.VersaoAtual.Conteudo);
    }

    [Fact(DisplayName = "Nenhuma coluna das três tabelas guarda em claro o texto da pessoa")]
    public async Task TextoDaPessoa_SoCifrado()
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        await cenario.GravarAsync();
        await using UniPlusDbContext contexto = cenario.CriarContexto();

        List<string> linhas = await contexto.Database.SqlQueryRaw<string>("""
            SELECT row_to_json(r)::text AS "Value" FROM selecao.recursos_apresentados r
            UNION ALL SELECT row_to_json(d)::text FROM selecao.decisoes_recorridas d
            UNION ALL SELECT row_to_json(v)::text FROM selecao.versoes_do_recurso v
            """).ToListAsync();

        string textoEmHexadecimal = Convert.ToHexStringLower(Encoding.UTF8.GetBytes(CenarioDoRecursoGravado.Texto));
        linhas.Should().HaveCountGreaterThanOrEqualTo(3);
        linhas.Should().NotContain(linha => linha.Contains("revisão da nota", StringComparison.Ordinal)
            || linha.Contains(textoEmHexadecimal, StringComparison.Ordinal));
    }

    [Fact(DisplayName = "O conteúdo cifrado de outra versão é recusado na leitura")]
    public async Task ConteudoDeOutraVersao_FalhaNaLeitura()
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        RecursoApresentado gravado = await cenario.GravarAsync();
        await cenario.ExecutarAsync($"""
            INSERT INTO selecao.versoes_do_recurso (id, recurso_id, numero, apresentada_em, hash_integridade, conteudo_cifrado, conteudo_hmac)
            SELECT '{Guid.CreateVersion7()}', recurso_id, 2, apresentada_em, hash_integridade, conteudo_cifrado, conteudo_hmac
            FROM selecao.versoes_do_recurso WHERE recurso_id = '{gravado.Id}';
            """);

        Func<Task> ler = () => cenario.LerAsync();

        (await ler.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("não pertencem");
    }

    [Fact(DisplayName = "De duas apresentações que não se viram, o banco grava uma e recusa a outra pela chave da inscrição no prazo")]
    public async Task DuasApresentacoes_GravaUma()
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        await cenario.GravarAsync();

        Func<Task> segunda = () => cenario.GravarAsync(CenarioDoRecursoGravado.Envio(OutroTexto));

        await ExigirChaveRepetidaAsync(segunda, IRecursosApresentados.ChaveDaInscricaoNoPrazo);
        (await cenario.LerAsync()).VersaoAtual.Conteudo.Should().Be(CenarioDoRecursoGravado.Envio().Conteudo);
    }

    [Fact(DisplayName = "De duas alterações da mesma versão, o banco grava uma e recusa a outra pelo número da versão")]
    public async Task DuasAlteracoes_GravaUma()
    {
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.CriarAsync(fixture);
        await cenario.GravarAsync();
        RecursoApresentado primeiraLeitura = await cenario.LerAsync();
        RecursoApresentado segundaLeitura = await cenario.LerAsync();
        await AcrescentarAsync(cenario, primeiraLeitura, CenarioDoRecursoGravado.Envio(OutroTexto));

        Func<Task> segunda = () => AcrescentarAsync(cenario, segundaLeitura, CenarioDoRecursoGravado.Envio("Outro pedido."));

        await ExigirChaveRepetidaAsync(segunda, IRecursosApresentados.ChaveDoNumeroDaVersao);
        (await cenario.LerAsync()).Versoes.Should().HaveCount(2);
    }

    private static async Task AcrescentarAsync(CenarioDoRecursoGravado cenario, RecursoApresentado recurso, EnvioDoRecurso envio)
    {
        VersaoDoRecurso versao = cenario.Alterar(recurso, envio);
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        await cenario.Repositorio(contexto).AcrescentarVersaoAsync(recurso, versao);
        await contexto.SaveChangesAsync();
    }

    private static async Task ExigirChaveRepetidaAsync(Func<Task> gravar, string chave) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada((await gravar.Should().ThrowAsync<DbUpdateException>()).Which)
            .Should().Be(chave);
}
