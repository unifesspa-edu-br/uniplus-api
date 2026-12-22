namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Infrastructure.Readers;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Montagem compartilhada dos testes das fases iniciadas (Postgres real): o processo publicado com uma fase e uma
/// etapa, o ato semeado no processo, a troca da chave gravada nele e a leitura das fases iniciadas num instante.
/// </summary>
internal sealed class CenarioDeFasesDoProcessoPublicado
{
    public static readonly DateTimeOffset Abertura = new(2040, 3, 10, 0, 0, 0, TimeSpan.Zero);

    private readonly ProcessoSeletivoDbFixture _fixture;

    public CenarioDeFasesDoProcessoPublicado(ProcessoSeletivoDbFixture fixture) => _fixture = fixture;

    public UniPlusDbContext CriarDbContext() => _fixture.CreateDbContext();

    public async Task<(Guid ProcessoId, FaseCronograma Fase, EtapaProcesso Etapa)> PublicadoAsync(string nome, DateTimeOffset? inicioDaFase = null)
    {
        ProcessoSeletivoPublicacaoSeeder.Resultado resultado = await ProcessoSeletivoPublicacaoSeeder.PublicarAsync(_fixture, nome, inicioDaFase);
        await using UniPlusDbContext context = _fixture.CreateDbContext();
        ProcessoSeletivo processo = await context.ProcessosSeletivos
            .Include(p => p.CronogramaFases).ThenInclude(f => f.Produtos)
            .Include(p => p.Etapas)
            .SingleAsync(p => p.Id == resultado.ProcessoId);
        return (processo.Id, processo.CronogramaFases.Single(), processo.Etapas.Single());
    }

    public async Task SemearAtoAsync(Guid processoId, IdentidadeDoItemDoEdital item, bool comContexto = false)
    {
        await using UniPlusDbContext semeadura = _fixture.CreateDbContext();
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(
            processoId, FinalidadeDoDocumento.DocumentoDeAto, "resultado.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        semeadura.DocumentosAPublicar.Add(documento);
        Guid versaoId = await semeadura.VersoesConfiguracao.Where(v => v.ProcessoSeletivoId == processoId).Select(v => v.Id).FirstAsync();
        ContextoDaPublicacao? contexto = comContexto ? new(Guid.NewGuid(), versaoId) : null;
        AtoDoProcesso ato = AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                Guid.CreateVersion7(), processoId, item.AtoCodigo, "Resultado", Numero: null,
                new DateOnly(2025, 12, 1), "Diretoria", "ceps", IdentificadoresDeTeste.NovoValor(), documento.Id, [], PublicacaoDoItemDoEdital.Original(item, PublicacaoDoItemDoEdital.PrimeiroCiclo, contexto: contexto)),
            TimeProvider.System.GetUtcNow()).Value!;
        await new AtoDoProcessoRepository(semeadura).AdicionarAsync(ato);
        await semeadura.SaveChangesAsync();
    }

    public async Task SubstituirAChaveDosAtosAsync(Guid processoId, string chave)
    {
        await using UniPlusDbContext context = _fixture.CreateDbContext();
        await context.AtosDoProcesso
            .Where(a => a.ProcessoSeletivoId == processoId)
            .ExecuteUpdateAsync(a => a.SetProperty(ato => ato.ItemDoEdital, chave));
    }

    public async Task<FasesIniciadas> IniciadasAsync(Guid processoId, DateTimeOffset agora, params IFonteDaAvaliacaoIniciadaNoLugar[] fontes)
    {
        await using UniPlusDbContext context = _fixture.CreateDbContext();
        return await new FasesIniciadasDoProcesso(context, TimeProvider.System, fontes, new ChamadasPublicadasReader(context)).ObterAsync(processoId, agora);
    }
}
