namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>A lista do resultado de uma chamada e o PDF assinado de cada parte dela, como o pedido de publicação os informa.</summary>
internal sealed record ListaDaChamadaAssinada(Guid DocumentoId, IReadOnlyList<ArquivoAssinadoDoAto> Assinados);

/// <summary>
/// Prepara a lista que a publicação do resultado preliminar exige: pedida pela conta que publica, com os arquivos gravados e cada PDF
/// devolvido assinado. Preparar de novo a mesma chamada reaproveita a lista.
/// </summary>
internal sealed class ListaAssinadaNoHostDeTeste(ResultadoDaChamadaNoHostDeTeste dados, WebApplicationFactory<HostAssemblyMarker> api)
{
    internal async Task<ListaDaChamadaAssinada> ProntaAsync(Guid chamadaId)
    {
        Guid documentoId = await PedirAsync(chamadaId);
        await dados.NoBancoAsync(db => ConcluirAsync(db, documentoId));
        return new(documentoId, await dados.NoBancoAsync(db => AssinarAsync(db, documentoId)));
    }

    /// <summary>O PDF assinado daquele arquivo gerado, já conferido pelo verificador.</summary>
    internal static DocumentoAPublicar Assinado(DocumentoAPublicar gerado)
    {
        DocumentoAPublicar assinado = DocumentoAPublicar.IniciarAssinado(gerado, TimeProvider.System, TimeSpan.FromMinutes(15));
        assinado.EnviarParaVerificacao("etag-ficticia").IsSuccess.Should().BeTrue();
        assinado.RegistrarVerificado(2048, gerado.HashSha256!, DateTimeOffset.UtcNow, assinado.ChaveDefinitivaPrevista, comparadoComOGerado: true)
            .Should().BeTrue();
        return assinado;
    }

    private async Task<Guid> PedirAsync(Guid chamadaId)
    {
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        PublicacaoDoResultadoNoHostDeTeste.DefinirIdentidade(escopo.ServiceProvider, ResultadoDaChamadaNoHostDeTeste.PublicaNoCga);
        await using IDbContextTransaction transacao =
            await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.BeginTransactionAsync();
        Result<Guid> resposta = await EnviarPedidoAsync(escopo.ServiceProvider, chamadaId);
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        await transacao.CommitAsync();
        return resposta.Value;
    }

    // Chamado direto, sem o barramento, para a geração não rodar: o teste grava os arquivos.
    private async Task<Result<Guid>> EnviarPedidoAsync(IServiceProvider servicos, Guid chamadaId)
    {
        PedirListaDaChamadaCommand pedido = new(dados.Processo.Id, dados.Fase.Id, chamadaId, dados.Preliminar.Id);
        (Result<Guid> resposta, _) = await PedirListaDaChamadaCommandHandler.Handle(pedido,
            servicos.GetRequiredService<ConferenciaDoPedidoDaLista>(), servicos.GetRequiredService<RegistroDoPedidoDoDocumento>(),
            servicos.GetRequiredService<IUserContext>(), servicos.GetRequiredService<TimeProvider>(),
            servicos.GetRequiredService<IUnitOfWork>(), CancellationToken.None);
        return resposta;
    }

    private static async Task<bool> ConcluirAsync(UniPlusDbContext db, Guid documentoId)
    {
        DocumentoDoResultado documento = await db.DocumentosDoResultado.SingleAsync(d => d.Id == documentoId);
        if (documento.Situacao == SituacaoDoDocumentoDoResultado.Pronto) return false;
        DocumentoAPublicar pdf = DocumentosDoResultadoDeTeste.Gravado(documento.ProcessoSeletivoId, FormatoDeDocumento.Pdf);
        DocumentoAPublicar ods = DocumentosDoResultadoDeTeste.Gravado(documento.ProcessoSeletivoId, FormatoDeDocumento.Ods);
        db.AddRange(pdf, ods);
        documento.Concluir([new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, pdf, []),
            new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, ods, [])], documento.PedidoEm.AddSeconds(1)).Should().BeTrue();
        await db.SaveChangesAsync();
        return true;
    }

    private static async Task<List<ArquivoAssinadoDoAto>> AssinarAsync(UniPlusDbContext db, Guid documentoId)
    {
        DocumentoDoResultado documento = await db.DocumentosDoResultado.Include(d => d.Arquivos).SingleAsync(d => d.Id == documentoId);
        List<ArquivoAssinadoDoAto> pares = [];
        foreach (ArquivoDoResultado parte in documento.Arquivos.Where(static a => a.Formato == FormatoDeDocumento.Pdf))
        {
            DocumentoAPublicar assinado = Assinado(await db.DocumentosAPublicar.SingleAsync(a => a.Id == parte.DocumentoAPublicarId));
            db.Add(assinado);
            pares.Add(new(parte.Id, assinado.Id));
        }

        await db.SaveChangesAsync();
        return pares;
    }
}
