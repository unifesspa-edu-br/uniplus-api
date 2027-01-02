namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

internal static class DecisaoLegivelDeTeste
{
    internal const string Justificativa = "A análise confirmou o pedido apresentado.";

    internal static Task<(JulgamentoDeRecurso Julgamento, MotivoDeDecisao Motivo)> GravarAsync(
        IServiceProvider servicos, RecursoApresentado recurso, Guid banca, Guid versao, DateTimeOffset instante, SentidoDoMotivo sentido) =>
        GravarComAsync(servicos, recurso, banca, versao, instante, sentido, static (banco, julgamento, colunas) =>
            RecursoEncaminhadoNoBanco.DecidirAsync(banco, julgamento, colunas));

    /// <summary>A decisão de uma só pessoa, sem votação, gravada com o mesmo conteúdo cifrado da decisão por votação.</summary>
    internal static Task<(JulgamentoDeRecurso Julgamento, MotivoDeDecisao Motivo)> GravarDeUmaSoPessoaAsync(
        IServiceProvider servicos, RecursoApresentado recurso, Guid banca, Guid versao, DateTimeOffset instante, SentidoDoMotivo sentido) =>
        GravarComAsync(servicos, recurso, banca, versao, instante, sentido, static (banco, julgamento, colunas) =>
            RecursoEncaminhadoNoBanco.DecidirPorUmaSoPessoaAsync(banco, julgamento, colunas));

    private static async Task<(JulgamentoDeRecurso Julgamento, MotivoDeDecisao Motivo)> GravarComAsync(
        IServiceProvider servicos, RecursoApresentado recurso, Guid banca, Guid versao, DateTimeOffset instante, SentidoDoMotivo sentido,
        Func<UniPlusDbContext, JulgamentoDeRecurso, string, Task> decidir)
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(
            recurso.ProcessoSeletivoId, recurso.InscricaoId, recurso.Decisoes[0].Decisao, instante);
        julgamento.Receber(recurso.Decisoes[0]);
        julgamento.Encaminhar(banca, versao, instante).IsSuccess.Should().BeTrue();
        MotivoDeDecisao motivo = MotivoFicticioDeTeste.Novo(julgamento.TipoDeDecisao, sentido);
        string colunas = await ColunasDaDecisaoAsync(servicos, motivo.Id, sentido);
        await GravarJulgamentoAsync(servicos, julgamento, motivo, colunas, decidir);
        return (julgamento, motivo);
    }

    private static async Task GravarJulgamentoAsync(IServiceProvider servicos, JulgamentoDeRecurso julgamento,
        MotivoDeDecisao motivo, string colunas, Func<UniPlusDbContext, JulgamentoDeRecurso, string, Task> decidir)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.AddRange(julgamento, motivo, MotivoFicticioDeTeste.EscolhidoPara(julgamento, motivo));
        await banco.SaveChangesAsync();
        await decidir(banco, julgamento, colunas);
    }

    /// <summary>As colunas da decisão, com o resultado e a justificativa cifrados como a banca os grava.</summary>
    internal static async Task<string> ColunasDaDecisaoAsync(IServiceProvider servicos, Guid motivoId, SentidoDoMotivo sentido)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        IServiceProvider provedor = escopo.ServiceProvider;
        Guid decisaoId = Guid.CreateVersion7();
        byte[] cabecalho = [(byte)sentido, .. motivoId.ToByteArray(bigEndian: true), .. Guid.Empty.ToByteArray(bigEndian: true)];
        byte[] conteudo = new ConteudoCompletadoEmBlocos(cabecalho, []).ParaBytes(1024);
        CifraPresaAoRegistro cifra = new(provedor.GetRequiredService<IUniPlusEncryptionService>(),
            provedor.GetRequiredService<IUniPlusBlindIndexService>(), "decisao_de_recurso");
        ConteudoCifradoDoRegistro resultado = await cifra.CifrarAsync(decisaoId, conteudo, CancellationToken.None);
        TextoSensivelCifrado justificativa = await provedor.GetRequiredService<ICifradorDeTextoSensivel>()
            .CifrarAsync(TextoSensivel.Criar(Justificativa), CancellationToken.None);
        return $"id='{decisaoId}'; resultado_cifrado={BytesSql(resultado.Cifrado)}; resultado_hmac={BytesSql(resultado.Hmac)}; "
            + $"justificativa_cifrada={BytesSql(justificativa.ParaBytes())}";
    }

    private static string BytesSql(byte[] bytes) => $"decode('{Convert.ToHexString(bytes)}', 'hex')";
}
