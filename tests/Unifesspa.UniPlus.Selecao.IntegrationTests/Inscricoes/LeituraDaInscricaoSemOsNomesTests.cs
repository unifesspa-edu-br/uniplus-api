namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static CenarioDaInscricaoGravada;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class LeituraDaInscricaoSemOsNomesTests(InscricaoDbFixture fixture)
{
    [Fact]
    public async Task ObterComEnviosAsync_ComNomesOmitidos_PreservaOutrasRespostasEGrupo()
    {
        CenarioDaInscricaoGravada cenario = new(fixture);
        Inscricao inscricao = InscricaoComNomes();
        await cenario.GravarAsync(inscricao);
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        InscricaoRepository repositorio = cenario.Repositorio(contexto);
        (Inscricao Inscricao, IReadOnlyList<EnvioDeFormulario> FormulariosEnviados) completa = (await repositorio.ObterComEnviosAsync(inscricao.Id))!.Value;
        (Inscricao Inscricao, IReadOnlyList<EnvioDeFormulario> FormulariosEnviados) omitida = (await repositorio.ObterComEnviosAsync(inscricao.Id, ["NOME", "NOME_SOCIAL"], CancellationToken.None))!.Value;
        IReadOnlyDictionary<string, JsonElement> respostas = omitida.Inscricao.Formulario.Preenchimento.Respostas;
        completa.Inscricao.Formulario.Preenchimento.Respostas.Keys.Should().Contain(["NOME", "NOME_SOCIAL", "DESEJA_NOME_SOCIAL"]);
        respostas.Keys.Should().NotContain(["NOME", "NOME_SOCIAL"]);
        respostas["DESEJA_NOME_SOCIAL"].GetBoolean().Should().BeTrue();
        omitida.Inscricao.Formulario.Preenchimento.Grupos["COMPOSICAO_FAMILIAR"].Single().Respostas["NOME"].GetString().Should().Be("Pessoa fictícia");
        omitida.FormulariosEnviados.Should().BeEquivalentTo(completa.FormulariosEnviados);
    }

    [Theory]
    [InlineData("NOME")]
    [InlineData("NOME_SOCIAL")]
    public async Task ObterComEnviosAsync_NomeCifradoInvalido_OmissaoEvitaDecifragem(string codigo)
    {
        CenarioDaInscricaoGravada cenario = new(fixture);
        Inscricao inscricao = InscricaoComNomes();
        await cenario.GravarAsync(inscricao);
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        await InvalidarCifraAsync(contexto, inscricao.Id, codigo);
        InscricaoRepository repositorio = cenario.Repositorio(contexto);
        Func<Task> semOmissao = async () => await repositorio.ObterComEnviosAsync(inscricao.Id);
        await semOmissao.Should().ThrowAsync<EncryptionFailureException>();
        (Inscricao Inscricao, IReadOnlyList<EnvioDeFormulario> FormulariosEnviados)? omitida = await repositorio.ObterComEnviosAsync(inscricao.Id, ["NOME", "NOME_SOCIAL"], CancellationToken.None);
        omitida.Should().NotBeNull();
        omitida!.Value.Inscricao.Formulario.Preenchimento.Respostas.Keys.Should().NotContain(["NOME", "NOME_SOCIAL"]);
    }

    private static async Task InvalidarCifraAsync(UniPlusDbContext contexto, Guid inscricaoId, string codigo)
    {
        RespostaDaInscricaoRecord linha = await contexto.Set<RespostaDaInscricaoRecord>().SingleAsync(r => r.InscricaoId == inscricaoId && r.DadoCodigo == codigo && r.OcorrenciaId == null);
        linha.ValorCifrado.Should().NotBeNull();
        linha.ValorCifrado = [1, 2, 3];
        await contexto.SaveChangesAsync();
    }

    private static Inscricao InscricaoComNomes()
    {
        Inscricao inicial = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        var respostas = new Dictionary<string, JsonElement>(inicial.Formulario.Preenchimento.Respostas, StringComparer.Ordinal);
        foreach (KeyValuePair<string, JsonElement> resposta in Respostas(("NOME", "Nome fictício"), ("NOME_SOCIAL", "Nome social fictício"), ("DESEJA_NOME_SOCIAL", true))) respostas.Add(resposta.Key, resposta.Value);
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new() { ["COMPOSICAO_FAMILIAR"] = [new("pessoa", Respostas(("NOME", "Pessoa fictícia")))] };
        var definicoes = new Dictionary<string, DefinicaoDaResposta>(inicial.Formulario.DefinicoesDasRespostas, StringComparer.Ordinal)
        {
            ["NOME"] = new(TipoDoValorDeResposta.Texto, false, true), ["NOME_SOCIAL"] = new(TipoDoValorDeResposta.Texto, false, true),
            ["DESEJA_NOME_SOCIAL"] = new(TipoDoValorDeResposta.SimOuNao, false, false),
        };
        var preenchimento = PreenchimentoDoCandidato.Criar(inicial.Formulario.Preenchimento.Opcoes, respostas, grupos, []);
        var formulario = FormularioDaInscricao.Reidratar(inicial.Formulario.VersaoFormularioId, preenchimento, inicial.Formulario.Derivados, definicoes, FormulariosDoProcessoDeTeste.Produtores(definicoes.Keys, ["COMPOSICAO_FAMILIAR"]));
        return Inscricao.Reidratar(inicial.Id, inicial.ProcessoSeletivoId, inicial.Titular, inicial.Estado, formulario, inicial.Revisao, new(inicial.CreatedAt, inicial.UpdatedAt));
    }
}
