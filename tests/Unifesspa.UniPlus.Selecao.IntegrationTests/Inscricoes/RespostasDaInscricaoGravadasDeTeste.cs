namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>Grava o nome e os tipos de deficiência no formulário de inscrição de uma pessoa fictícia, que só pode ser preenchido uma vez.</summary>
internal static class RespostasDaInscricaoGravadasDeTeste
{
    internal static async Task GravarAsync(CascadingFixture fixture, ConvocadosParaAsBancasDeTeste convocados, EnvioAConferir pessoa,
        string? nome, params string[] tiposDeDeficiencia)
    {
        Guid preenchimentoId = Guid.CreateVersion7();
        List<RespostaDaInscricaoRecord> respostas = [.. tiposDeDeficiencia.Select((tipo, posicao) => Tipo(pessoa, preenchimentoId, tipo, posicao))];
        if (nome is not null) respostas.Add(await NomeAsync(fixture, pessoa, preenchimentoId, nome));
        await convocados.NoBancoAsync(db =>
        {
            db.PreenchimentosDoFormulario.Add(RespostaDaInscricaoDeTeste.Preenchimento(preenchimentoId, pessoa.InscricaoId, Guid.CreateVersion7()));
            db.RespostasDaInscricao.AddRange(respostas);
            return db.SaveChangesAsync();
        });
    }

    private static RespostaDaInscricaoRecord Tipo(EnvioAConferir pessoa, Guid preenchimentoId, string codigo, int posicao)
    {
        RespostaDaInscricaoRecord resposta = RespostaDaInscricaoDeTeste.Informada(pessoa.InscricaoId, preenchimentoId, "TIPO_DEFICIENCIA", TipoDoValorDeResposta.Opcao);
        resposta.Posicao = posicao;
        resposta.ValorCodigo = codigo;
        return resposta;
    }

    // O nome é gravado cifrado, como na inscrição.
    private static async Task<RespostaDaInscricaoRecord> NomeAsync(
        CascadingFixture fixture, EnvioAConferir pessoa, Guid preenchimentoId, string nome)
    {
        RespostaDaInscricaoRecord resposta = RespostaDaInscricaoDeTeste.Informada(pessoa.InscricaoId, preenchimentoId, "NOME", TipoDoValorDeResposta.Texto);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        ValorGravadoDaResposta valores = new(escopo.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>(), new RespostasCifradasLidas());
        await valores.GravarAsync(resposta, JsonSerializer.SerializeToElement(nome),
            new DefinicaoDaResposta(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: true), municipio: null, CancellationToken.None);
        return resposta;
    }
}
