namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

/// <summary>
/// O comprovante do envio de uma convocação volta do banco como foi emitido, numerado por formulário e convocação, e as
/// leituras da inscrição não o enxergam.
/// </summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ComprovanteGravadoDaConvocacaoTests(InscricaoDbFixture fixture)
{
    private const string Numero = "000941";
    private const string Habilitacao = "HABILITACAO";
    private const string Heteroidentificacao = "HETEROIDENTIFICACAO";

    private static readonly DateTimeOffset Instante = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);

    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact(DisplayName = "O comprovante da convocação volta do banco com a convocação, os sensíveis e a integridade que confere")]
    public async Task ObterComprovanteDaConvocacao_VoltaComoFoiEmitido()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        ConvocacaoDoComprovante convocacao = Convocacao(Guid.CreateVersion7(), Habilitacao);
        ComprovanteInscricao envio = Emitir(inscricao, convocacao, Instante);
        await _cenario.GravarAsync(inscricao, envio);
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();

        ComprovanteNaPosicao? lido = await _cenario.Comprovantes(contexto)
            .ObterComprovanteDaConvocacaoAsync(inscricao.Id, convocacao.ConvocacaoId, Habilitacao, 1);

        lido!.Comprovante.Should().BeEquivalentTo(envio, static opcoes => opcoes.Excluding(static c => c.Respostas)
            .Excluding(static c => c.RespostasSensiveis).Excluding(static c => c.Derivados));
        lido.Comprovante.RespostasSensiveis["IDENTIDADE_GENERO"].GetString().Should().Be("PESSOA_CIS");
        lido.Comprovante.IntegridadeConfere().Should().BeTrue();
        (lido.Numero, lido.Total).Should().Be((1, 1));
    }

    [Fact(DisplayName = "A resposta sobre o vínculo volta do banco como o envio a usou, e a falta dela também")]
    public async Task ObterComprovanteDaConvocacao_VoltaComARespostaSobreOVinculo()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.KevinCarvalho, Guid.CreateVersion7());
        ConvocacaoDoComprovante semResposta = Convocacao(Guid.CreateVersion7(), Habilitacao);
        VinculoVerificado resposta = new(PossuiVinculo: true, Instante.AddMinutes(-5));
        await _cenario.GravarAsync(inscricao,
            Emitir(inscricao, semResposta, Instante), Emitir(inscricao, semResposta with { Vinculo = resposta }, Instante.AddHours(1)));
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        ComprovanteDaInscricaoRepository comprovantes = _cenario.Comprovantes(contexto);

        ComprovanteNaPosicao? primeiro = await comprovantes.ObterComprovanteDaConvocacaoAsync(inscricao.Id, semResposta.ConvocacaoId, Habilitacao, 1);
        ComprovanteNaPosicao? segundo = await comprovantes.ObterComprovanteDaConvocacaoAsync(inscricao.Id, semResposta.ConvocacaoId, Habilitacao, 2);

        (primeiro!.Comprovante.Vinculo, primeiro.Comprovante.IntegridadeConfere()).Should().Be(((VinculoVerificado?)null, true));
        (segundo!.Comprovante.Vinculo, segundo.Comprovante.IntegridadeConfere()).Should().Be((resposta, true));
        (await VinculosQueABancaLeAsync(contexto, inscricao.Id)).Should().Equal(null, resposta);
    }

    private static async Task<IEnumerable<VinculoVerificado?>> VinculosQueABancaLeAsync(UniPlusDbContext contexto, Guid inscricaoId) =>
        (await new LeitorDosEnviosDasInscricoes(contexto).ListarAsync([inscricaoId], CancellationToken.None))
            .Comprovantes.OrderBy(static comprovante => comprovante.Instante).Select(static comprovante => comprovante.Vinculo);

    [Theory(DisplayName = "O banco recusa a resposta sobre o vínculo pela metade ou no comprovante da inscrição")]
    [InlineData("possui_vinculo = true")]
    [InlineData("vinculo_consultado_em = now()")]
    [InlineData("possui_vinculo = true, vinculo_consultado_em = now(), convocacao_id = NULL, formulario_codigo = NULL, versao_configuracao_id = NULL, modalidade_codigo = NULL, modalidade_nome = NULL")]
    public async Task Gravar_RespostaIncompletaOuSemConvocacao_EhRecusada(string alteracao)
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.KevinCarvalho, Guid.CreateVersion7());
        await _cenario.GravarAsync(inscricao, Emitir(inscricao, Convocacao(Guid.CreateVersion7(), Habilitacao), Instante));
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        string sql = $"UPDATE selecao.comprovantes_inscricao SET {alteracao} WHERE inscricao_id = {{0}}";

        Func<Task> alterar = () => contexto.Database.ExecuteSqlRawAsync(sql, inscricao.Id);

        (await alterar.Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be("ck_comprovantes_inscricao_vinculo");
    }

    [Fact(DisplayName = "A numeração é a do formulário na convocação, na ordem de emissão")]
    public async Task Comprovantes_SaoNumeradosPorFormularioEConvocacao()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.KevinCarvalho, Guid.CreateVersion7());
        Guid convocacao = Guid.CreateVersion7();
        ComprovanteInscricao novoEnvio = Emitir(inscricao, Convocacao(convocacao, Habilitacao), Instante.AddHours(1));
        await _cenario.GravarAsync(inscricao, novoEnvio, Emitir(inscricao, Convocacao(convocacao, Habilitacao), Instante));
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        ComprovanteDaInscricaoRepository comprovantes = _cenario.Comprovantes(contexto);

        ComprovanteNaPosicao? ultimo = await comprovantes.ObterComprovanteDaConvocacaoAsync(inscricao.Id, convocacao, Habilitacao, 2);

        (ultimo!.Comprovante.Id, ultimo.Total, ultimo.Vale).Should().Be((novoEnvio.Id, 2, true));
        (await comprovantes.ObterComprovanteDaConvocacaoAsync(inscricao.Id, convocacao, Habilitacao, 3)).Should().BeNull();
    }

    [Fact(DisplayName = "A contagem separa o formulário e a convocação, e não conta o comprovante da inscrição")]
    public async Task ContarComprovantes_SeparaPorFormularioEConvocacao()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.KevinCarvalho, Guid.CreateVersion7());
        (Guid primeira, Guid segunda) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        await GravarEnviosDeDuasConvocacoesAsync(inscricao, primeira, segunda);
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();

        IReadOnlyList<ComprovantesDoFormularioNaConvocacao> contagens =
            await _cenario.Comprovantes(contexto).ContarComprovantesDasConvocacoesAsync(inscricao.Id);

        contagens.Should().BeEquivalentTo(
        [
            new ComprovantesDoFormularioNaConvocacao(primeira, Habilitacao, 2),
            new ComprovantesDoFormularioNaConvocacao(primeira, Heteroidentificacao, 1),
            new ComprovantesDoFormularioNaConvocacao(segunda, Habilitacao, 1),
        ]);
    }

    [Fact(DisplayName = "As leituras da inscrição não enxergam o comprovante da convocação, anterior ou posterior ao dela")]
    public async Task LeiturasDaInscricao_NaoEnxergamOComprovanteDaConvocacao()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        ComprovanteInscricao daInscricao = Enviar(inscricao, Numero, EnvioComAmplaConcorrencia()).Value!;
        Guid convocacao = Guid.CreateVersion7();
        await _cenario.GravarAsync(inscricao, daInscricao,
            Emitir(inscricao, Convocacao(convocacao, Habilitacao), Instante.AddDays(-1)),
            Emitir(inscricao, Convocacao(convocacao, Habilitacao), Instante.AddDays(1)));

        await ConferirLeiturasDaInscricaoAsync(inscricao.Id, daInscricao);
    }

    private Task GravarEnviosDeDuasConvocacoesAsync(Inscricao inscricao, Guid primeira, Guid segunda)
    {
        ComprovanteInscricao daInscricao = Enviar(inscricao, Numero, EnvioComAmplaConcorrencia()).Value!;
        return _cenario.GravarAsync(inscricao, daInscricao,
            Emitir(inscricao, Convocacao(primeira, Habilitacao), Instante),
            Emitir(inscricao, Convocacao(primeira, Habilitacao), Instante.AddHours(1)),
            Emitir(inscricao, Convocacao(primeira, Heteroidentificacao), Instante),
            Emitir(inscricao, Convocacao(segunda, Habilitacao), Instante));
    }

    private static ConteudoDoEnvio EnvioComAmplaConcorrencia() => new()
    {
        Instante = Instante,
        Avaliacao = FormularioDeTeste.AvaliacaoSemOcultos with
        {
            Modalidades = new(SituacaoDasModalidades.Concorre, [new("AC", "Ampla concorrência", 0)], [], new([], [])),
        },
    };

    private async Task ConferirLeiturasDaInscricaoAsync(Guid inscricaoId, ComprovanteInscricao daInscricao)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        ComprovanteDaInscricaoRepository comprovantes = _cenario.Comprovantes(contexto);

        ComprovanteNaPosicao? primeiro = await comprovantes.ObterComprovanteAsync(inscricaoId, 1);

        (primeiro!.Comprovante.Id, primeiro.Total).Should().Be((daInscricao.Id, 1));
        (await comprovantes.ObterComprovanteAsync(inscricaoId, 2)).Should().BeNull();
        (await comprovantes.ObterEmissoesAsync([inscricaoId])).Should().Equal(new EmissaoDoComprovante(inscricaoId, Instante));
        (await comprovantes.ObterPrimeirosEnviosAsync([inscricaoId]))[inscricaoId].Should().Be(Instante);
        (await comprovantes.ObterModalidadesDoComprovanteMaisRecenteAsync([inscricaoId]))[inscricaoId].Primeira.Should().Equal("AC");
    }

    private static ConvocacaoDoComprovante Convocacao(Guid convocacaoId, string formulario) =>
        new(convocacaoId, formulario, Guid.CreateVersion7(), new("LB_EP", "Baixa renda e escola pública"), Vinculo: null);

    private static ComprovanteInscricao Emitir(Inscricao inscricao, ConvocacaoDoComprovante convocacao, DateTimeOffset instante) =>
        ComprovanteInscricao.EmitirDaConvocacao(inscricao.Id, Numero, instante,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas(("NOME_SOCIAL", "Ariel")), SemGrupos(), [])
                .ComRespostasSensiveis(Respostas(("IDENTIDADE_GENERO", "PESSOA_CIS"))),
            Respostas(), [], convocacao);
}
