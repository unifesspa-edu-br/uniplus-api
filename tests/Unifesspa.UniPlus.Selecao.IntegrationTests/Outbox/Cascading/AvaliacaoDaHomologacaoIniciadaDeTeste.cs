namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class AvaliacaoDaHomologacaoIniciadaDeTeste
{
    internal static async Task SemearAsync(CascadingFixture fixture, Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo processoPublicado = await db.ProcessosSeletivos.Include(p => p.CronogramaFases)
            .ThenInclude(f => f.Produtos).SingleAsync(p => p.Id == processo);
        FaseCronograma fase = processoPublicado.CronogramaFases.Single(f => f.Chave.Valor == "fase_resultado_final");
        DocumentoAPublicar documento = CriarDocumento(processo);
        db.DocumentosAPublicar.Add(documento);
        IdentidadeDoItemDoEdital item = IdentidadeDoItemDoEdital.DaFase(fase, fase.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo));
        await new AtoDoProcessoRepository(db).AdicionarAsync(CriarAto(processo, documento.Id, item));
        await db.SaveChangesAsync();
        FasesIniciadas iniciadas = (await escopo.ServiceProvider.GetRequiredService<IFasesIniciadasDoProcesso>().ObterAgoraAsync(processo)).Fases;
        iniciadas.AvaliacaoComecou(LugarDaDecisao.DaFase(fase.TipoFaseOrigemId)).Should().BeTrue();
    }

    private static DocumentoAPublicar CriarDocumento(Guid processo)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(processo, FinalidadeDoDocumento.DocumentoDeAto,
            "resultado.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        return documento;
    }

    private static AtoDoProcesso CriarAto(Guid processo, Guid documento, IdentidadeDoItemDoEdital item) =>
        AtoDoProcesso.Registrar(new NovoAtoDoProcesso(
            Guid.CreateVersion7(), processo, item.AtoCodigo, "Resultado", Numero: null,
            new DateOnly(2025, 12, 1), "Diretoria", "ceps", IdentificadoresDeTeste.NovoValor(), documento, [],
            PublicacaoDoItemDoEdital.Original(item, PublicacaoDoItemDoEdital.PrimeiroCiclo)), TimeProvider.System.GetUtcNow()).Value!;
}
