namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using System.Security.Cryptography;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

internal sealed class CenarioDaConsultaComPostgres(AsyncServiceScope escopo,
    ProcessoDoEnemPublicadoDeTeste.Publicado processo, AtoAutorizadoDaBanca ato) : IAsyncDisposable
{
    public IServiceProvider Servicos => escopo.ServiceProvider;
    public UniPlusDbContext Banco => Servicos.GetRequiredService<UniPlusDbContext>();
    public ProcessoDoEnemPublicadoDeTeste.Publicado Processo => processo;
    public AtoAutorizadoDaBanca Ato => ato;

    public static async Task<CenarioDaConsultaComPostgres> CriarAsync(CascadingFixture fixture, DateTimeOffset? fimDasInscricoes = null)
    {
        ProcessoDoEnemPublicadoDeTeste.Publicado processo = await ProcessoDoEnemPublicadoDeTeste.SemearEPublicarAsync(fixture, fimDasInscricoes);
        AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        AtoAutorizadoDaBanca ato = await ProcessoDoEnemPublicadoDeTeste.AtoDaBancaAsync(escopo.ServiceProvider, processo.ProcessoId);
        return new(escopo, processo, ato);
    }

    public async Task<Guid[]> InscreverAsync(int quantidade)
    {
        Guid[] ids = [.. Enumerable.Range(0, quantidade).Select(_ => Guid.CreateVersion7())];
        foreach (Guid id in ids) Adicionar(id);
        await Banco.SaveChangesAsync();
        await ComprovanteDeTeste.InserirAsync(Banco, ids);
        Banco.ChangeTracker.Clear();
        return ids;
    }

    public async Task<Guid> InscreverPosteriorAsync()
    {
        Guid id = Guid.Parse($"ffffffff-{processo.ProcessoId.ToString()[9..]}");
        Adicionar(id);
        await Banco.SaveChangesAsync();
        await ComprovanteDeTeste.InserirAsync(Banco, [id]);
        Banco.ChangeTracker.Clear();
        return id;
    }

    private void Adicionar(Guid id)
    {
        Banco.Inscricoes.Add(CriarInscricao(id));
        AdicionarRespostasEPreenchimento(id);
    }

    private InscricaoRecord CriarInscricao(Guid id) => new()
    {
        Id = id,
        ProcessoSeletivoId = processo.ProcessoId,
        CpfIndice = SHA256.HashData(id.ToByteArray()),
        ContaId = $"conta-{id:N}",
        EmissorToken = "https://issuer",
        Situacao = SituacaoInscricao.Enviada,
        VersaoFormularioId = ato.VersaoConfiguracaoId,
        OfertaCursoId = processo.OfertaTecnologicaId == Guid.Empty ? null : processo.OfertaTecnologicaId,
        NumeroInscricao = $"UNI-{id.ToString("N")[^16..]}",
        Revisao = 1,
        CreatedAt = DateTimeOffset.UnixEpoch
    };

    private void AdicionarRespostasEPreenchimento(Guid id)
    {
        Banco.RespostasDaInscricao.Add(new RespostaDaInscricaoRecord
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = id,
            PreenchimentoId = id,
            DadoCodigo = EdicoesDoEnem.Dado,
            Origem = OrigemDaResposta.Informada,
            Tipo = TipoDoValorDeResposta.Opcao,
            ValorCodigo = ProcessoDoEnemPublicadoDeTeste.Edicao
        });
        AdicionarPreenchimento(id);
    }

    private void AdicionarPreenchimento(Guid id)
    {
        Banco.PreenchimentosDoFormulario.Add(new PreenchimentoDoFormularioRecord
        {
            Id = id,
            InscricaoId = id,
            FormularioCodigo = "INSCRICAO",
            FaseChave = "INSCRICAO",
            VersaoConfiguracaoId = ato.VersaoConfiguracaoId,
            Motivo = MotivoDoPreenchimento.Formulario,
            Situacao = SituacaoDoPreenchimento.Rascunho,
            CreatedAt = DateTimeOffset.UnixEpoch
        });
    }

    public ConsultarApuracaoDaHomologacaoQuery Pedido(PedidoDaPaginaDaApuracao? pagina = null,
        SugestaoPedida sugestao = SugestaoPedida.Todas, string? numero = null) =>
        new(new(processo.ProcessoId, ato.Fase.FaseId, ato.Vinculos.BancaId, ato, new(sugestao, SituacaoDoParecerPedida.Todas, numero),
            pagina ?? new(null, null, 3, PaginationDirection.Next)));

    public async Task<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> ConsultarAsync(ConsultarApuracaoDaHomologacaoQuery? pedido = null)
    {
        Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> resultado = await ConsultarResultadoAsync(pedido ?? Pedido());
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    public Task<Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>>> ConsultarResultadoAsync(ConsultarApuracaoDaHomologacaoQuery pedido) =>
        ConsultaDeTeste.ConsultarAsync(Servicos, pedido);

    public ValueTask DisposeAsync() => escopo.DisposeAsync();
}
