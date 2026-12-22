namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Security.Cryptography;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

[Trait("Category", "Integration")]
public sealed class InscritosDaEdicaoDoEnemTests : IClassFixture<InscricaoDbFixture>
{
    private readonly InscricaoDbFixture _fixture;

    public InscritosDaEdicaoDoEnemTests(InscricaoDbFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task ListarIdsDasInscricoes_InscricaoComDuasEdicoes_ApareceUmaVezEmCadaEdicaoDeclarada()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        Guid inscricao = await InscreverAsync(_fixture, escopo, PersonasDeTeste.Candidatas[0]);
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        await DeclararOutraEdicaoAsync(contexto, inscricao);
        InscritosDaEdicaoDoEnem leitor = new(contexto, RepositoriosDaInscricaoDeTeste.Valores(_fixture));
        (await leitor.ListarIdsDasInscricoesAsync(escopo.ProcessoId, Edicao)).Should().Equal(inscricao);
        (await leitor.ListarIdsDasInscricoesAsync(escopo.ProcessoId, "2024")).Should().Equal(inscricao);
        (await leitor.ListarIdsDasInscricoesAsync(escopo.ProcessoId, "2023")).Should().BeEmpty();
    }

    [Fact]
    public async Task ListarIdsDasInscricoes_RascunhoECancelada_FicamFora()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        Guid enviada = await InscreverAsync(_fixture, escopo, PersonasDeTeste.Candidatas[0]);
        await InscreverAsync(_fixture, escopo, PersonasDeTeste.Candidatas[1], SituacaoInscricao.Rascunho);
        await InscreverAsync(_fixture, escopo, PersonasDeTeste.Candidatas[2], SituacaoInscricao.Cancelada);
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        var leitor = new InscritosDaEdicaoDoEnem(contexto, RepositoriosDaInscricaoDeTeste.Valores(_fixture));
        (await leitor.ListarIdsDasInscricoesAsync(escopo.ProcessoId, Edicao)).Should().Equal(enviada);
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(1001)]
    public async Task ListarIdsDasInscricoes_MuitasInscricoes_RetornaTodosOsIdsOrdenados(int quantidade)
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        Guid inscricao = await InscreverAsync(_fixture, escopo, PersonasDeTeste.Candidatas[0]);
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        await AdicionarInscricoesAsync(contexto, inscricao, quantidade - 1);
        var leitor = new InscritosDaEdicaoDoEnem(contexto, RepositoriosDaInscricaoDeTeste.Valores(_fixture));
        IReadOnlyList<Guid> ids = await leitor.ListarIdsDasInscricoesAsync(escopo.ProcessoId, Edicao);
        ids.Should().HaveCount(quantidade).And.OnlyHaveUniqueItems().And.BeInAscendingOrder();
    }

    [Fact]
    public async Task ListarCpfsDasInscricoes_IdsSelecionados_RetornaSomenteCpfsUnicosOrdenados()
    {
        Escopo primeiro = await NovoEscopoAsync(_fixture);
        Escopo segundo = await NovoEscopoAsync(_fixture);
        Guid pessoa = await InscreverAsync(_fixture, primeiro, PersonasDeTeste.Candidatas[0]);
        Guid repetida = await InscreverAsync(_fixture, segundo, PersonasDeTeste.Candidatas[0]);
        Guid outra = await InscreverAsync(_fixture, primeiro, PersonasDeTeste.Candidatas[1]);
        await InscreverAsync(_fixture, primeiro, PersonasDeTeste.Candidatas[2]);
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        var leitor = new InscritosDaEdicaoDoEnem(contexto, RepositoriosDaInscricaoDeTeste.Valores(_fixture));
        string[] esperados = [.. new[] { PersonasDeTeste.Candidatas[0].Cpf, PersonasDeTeste.Candidatas[1].Cpf }.Order(StringComparer.Ordinal)];
        (await leitor.ListarCpfsDasInscricoesAsync([outra, pessoa, repetida])).Should().Equal(esperados);
    }

    [Fact]
    public async Task ListarCpfsDasInscricoes_MilIds_ConsultaAsInscricoesPedidas()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        Guid inscricao = await InscreverAsync(_fixture, escopo, PersonasDeTeste.Candidatas[0]);
        Guid[] ids = [inscricao, .. Enumerable.Range(0, 999).Select(_ => Guid.NewGuid())];
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        var leitor = new InscritosDaEdicaoDoEnem(contexto, RepositoriosDaInscricaoDeTeste.Valores(_fixture));
        (await leitor.ListarCpfsDasInscricoesAsync(ids)).Should().Equal(PersonasDeTeste.Candidatas[0].Cpf);
    }

    [Fact]
    public async Task ListarCpfsDasInscricoes_ListaVazia_RetornaVazioSemConsultarBanco()
    {
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        await contexto.DisposeAsync();
        var leitor = new InscritosDaEdicaoDoEnem(contexto, RepositoriosDaInscricaoDeTeste.Valores(_fixture));
        (await leitor.ListarCpfsDasInscricoesAsync([])).Should().BeEmpty();
    }

    [Fact]
    public async Task ListarCpfsDasInscricoes_MaisDeMilIds_LancaArgumentException()
    {
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        var leitor = new InscritosDaEdicaoDoEnem(contexto, RepositoriosDaInscricaoDeTeste.Valores(_fixture));
        Guid[] ids = [.. Enumerable.Range(0, 1001).Select(_ => Guid.NewGuid())];
        Func<Task> listar = () => leitor.ListarCpfsDasInscricoesAsync(ids);
        await listar.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task ListarIndicesDasInscricoesAsync_SelecionadasECancelada_RetornaIndicesDistintos()
    {
        Escopo primeiro = await NovoEscopoAsync(_fixture);
        Escopo segundo = await NovoEscopoAsync(_fixture);
        Guid pessoa = await InscreverAsync(_fixture, primeiro, PersonasDeTeste.Candidatas[0]);
        Guid repetida = await InscreverAsync(_fixture, segundo, PersonasDeTeste.Candidatas[0]);
        Guid cancelada = await InscreverAsync(_fixture, primeiro, PersonasDeTeste.Candidatas[1], SituacaoInscricao.Cancelada);
        await InscreverAsync(_fixture, primeiro, PersonasDeTeste.Candidatas[2]);
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        List<byte[]> esperados = await contexto.Inscricoes.Where(i => i.Id == pessoa || i.Id == cancelada).Select(i => i.CpfIndice).ToListAsync();
        var leitor = new InscritosDaEdicaoDoEnem(contexto, RepositoriosDaInscricaoDeTeste.Valores(_fixture));
        (await leitor.ListarIndicesDasInscricoesAsync([pessoa, repetida, cancelada]))
            .Should().BeEquivalentTo(esperados.Select(indice => IndiceCegoDoCpf.De(indice)));
    }

    [Fact]
    public async Task ListarIndicesDasInscricoesAsync_ListaVazia_RetornaVazioSemConsultarBanco()
    {
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        await contexto.DisposeAsync();
        var leitor = new InscritosDaEdicaoDoEnem(contexto, RepositoriosDaInscricaoDeTeste.Valores(_fixture));
        (await leitor.ListarIndicesDasInscricoesAsync([])).Should().BeEmpty();
    }

    [Fact]
    public async Task ListarIndicesDasInscricoesAsync_MaisDeMilIds_LancaArgumentException()
    {
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        var leitor = new InscritosDaEdicaoDoEnem(contexto, RepositoriosDaInscricaoDeTeste.Valores(_fixture));
        Guid[] ids = [.. Enumerable.Range(0, 1001).Select(_ => Guid.NewGuid())];
        Func<Task> listar = () => leitor.ListarIndicesDasInscricoesAsync(ids);
        await listar.Should().ThrowAsync<ArgumentException>();
    }

    private static async Task DeclararOutraEdicaoAsync(UniPlusDbContext contexto, Guid inscricao)
    {
        RespostaDaInscricaoRecord primeira = await contexto.RespostasDaInscricao.SingleAsync(r => r.InscricaoId == inscricao && r.ValorCodigo == Edicao);
        contexto.RespostasDaInscricao.Add(new RespostaDaInscricaoRecord
        {
            Id = Guid.NewGuid(),
            InscricaoId = inscricao,
            PreenchimentoId = primeira.PreenchimentoId,
            DadoCodigo = primeira.DadoCodigo,
            Origem = primeira.Origem,
            Tipo = primeira.Tipo,
            Posicao = 1,
            ValorCodigo = "2024",
        });
        await contexto.SaveChangesAsync();
    }

    private static async Task AdicionarInscricoesAsync(UniPlusDbContext contexto, Guid inscricaoId, int quantidade)
    {
        InscricaoRecord modelo = await contexto.Inscricoes.SingleAsync(i => i.Id == inscricaoId);
        RespostaDaInscricaoRecord edicao = await contexto.RespostasDaInscricao.SingleAsync(r => r.InscricaoId == inscricaoId && r.ValorCodigo == Edicao);
        for (int numero = 0; numero < quantidade; numero++)
        {
            Guid id = Guid.NewGuid();
            contexto.Inscricoes.Add(CopiarInscricao(modelo, id));
            contexto.PreenchimentosDoFormulario.Add(CriarPreenchimento(modelo, id));
            contexto.RespostasDaInscricao.Add(CopiarEdicao(edicao, id));
        }
        await contexto.SaveChangesAsync();
    }

    private static InscricaoRecord CopiarInscricao(InscricaoRecord modelo, Guid id) => new()
    {
        Id = id,
        ProcessoSeletivoId = modelo.ProcessoSeletivoId,
        CpfIndice = SHA256.HashData(id.ToByteArray()),
        ContaId = $"conta-{id:N}",
        EmissorToken = modelo.EmissorToken,
        Situacao = modelo.Situacao,
        VersaoFormularioId = modelo.VersaoFormularioId,
        NumeroInscricao = $"UNI-{id.ToString("N")[..16]}",
        Revisao = 1,
        CreatedAt = modelo.CreatedAt,
    };

    private static PreenchimentoDoFormularioRecord CriarPreenchimento(InscricaoRecord modelo, Guid id) => new()
    {
        Id = id,
        InscricaoId = id,
        FormularioCodigo = "INSCRICAO",
        FaseChave = "INSCRICAO",
        VersaoConfiguracaoId = modelo.VersaoFormularioId,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Rascunho,
        CreatedAt = modelo.CreatedAt,
    };

    private static RespostaDaInscricaoRecord CopiarEdicao(RespostaDaInscricaoRecord modelo, Guid id) => new()
    {
        Id = Guid.NewGuid(),
        InscricaoId = id,
        PreenchimentoId = id,
        DadoCodigo = modelo.DadoCodigo,
        Origem = modelo.Origem,
        Tipo = modelo.Tipo,
        Posicao = modelo.Posicao,
        ValorCodigo = modelo.ValorCodigo,
    };
}
