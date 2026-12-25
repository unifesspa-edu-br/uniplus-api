namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static ProcessoComHabilitacaoDeTeste;

/// <summary>Do envio pela rota até o que a banca lê: os arquivos verificados que constam do comprovante. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ArquivoForaDoComprovanteNaBancaTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "O arquivo verificado depois do envio conta para a banca quando um novo envio o inclui")]
    public async Task VerificadoDepoisDoEnvio_ContaNoEnvioSeguinte()
    {
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(
            fixture, Montar(nameof(VerificadoDepoisDoEnvio_ContaNoEnvioSeguinte)));
        Guid convocacao = (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
        Guid antes = (await AnexarVerificadoAsync(candidata, convocacao, DocumentoDeTodos)).Arquivo;
        Guid depois = await AnexarEmVerificacaoAsync(candidata, convocacao);
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        await VerificarComOutroConteudoAsync(candidata, depois);

        Guid[] noPrimeiroEnvio = await DaBancaAsync(candidata);
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        Guid[] noSegundoEnvio = await DaBancaAsync(candidata);

        noPrimeiroEnvio.Should().Equal(antes);
        noSegundoEnvio.Should().BeEquivalentTo([antes, depois]);
    }

    private static async Task<Guid> AnexarEmVerificacaoAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        Guid exigencia = await ExigenciaAsync(candidata, convocacao, DocumentoDeTodos);
        Guid arquivo = (await IniciarAsync(candidata, convocacao, Pedido(exigencia))).Arquivo;
        await ConfirmarAsync(candidata, convocacao, arquivo);
        return arquivo;
    }

    private static Task<int> VerificarComOutroConteudoAsync(CandidataInscritaDeTeste candidata, Guid arquivoId) => candidata.ConsultarAsync(async db =>
    {
        ArquivoDaApresentacao arquivo = await db.Set<ArquivoDaApresentacao>().SingleAsync(a => a.Id == arquivoId);
        arquivo.RegistrarVerificado(2048, new string('b', 64), FormatoPermitido.Pdf).Should().BeTrue();
        return await db.SaveChangesAsync();
    });

    // A mesma leitura e a mesma comparação que o cadastro da banca usa.
    private static Task<Guid[]> DaBancaAsync(CandidataInscritaDeTeste candidata) => candidata.ConsultarAsync(async db =>
    {
        LeitorDosEnviosDasInscricoes leitor = new(db);
        EnviosDasInscricoes envios = await leitor.ListarAsync([candidata.InscricaoId], CancellationToken.None);
        DocumentosDosEnvios lidos = await leitor.ListarDocumentosAsync(
            [.. envios.Formularios.Select(static formulario => formulario.PreenchimentoId)],
            [.. envios.MaisRecentesDeCadaEnvio().Select(static comprovante => comprovante.Id)], CancellationToken.None);
        ArquivosDosComprovantes comprovados = lidos.ComprovadosDe(candidata.InscricaoId);
        return lidos.Arquivos.Where(arquivo => lidos.Apresentacoes.Any(documento => documento.Id == arquivo.ApresentacaoId
            && comprovados.Contem(documento, arquivo))).Select(static arquivo => arquivo.Id).ToArray();
    });
}
