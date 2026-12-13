namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static SubmeterInscricaoConsultaDepoisDoEnvioTests;

public sealed class CalculosDaFamiliaNaRespostaComCorrecaoTests
{
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, false, false)]
    public async Task Responder_CorrecaoDaFamilia_UsaCalculosDoEnvio(bool raiz, bool alterado, bool maiorGravado)
    {
        Cenario cenario = await CriarAsync();
        cenario.GravarCalculosDistintos(maiorGravado);
        PedidoDoRascunho pedido = await PedidoAsync(cenario, raiz, alterado);
        FluxoDaInscricaoDeTeste fluxo = new() { Processos = cenario.Processos, Codecs = cenario.Codecs };
        RespostaDoRascunho resposta = new(new VisaoDaInscricaoDoCandidato(fluxo.Correcoes, new DocumentosEnviadosDaInscricao(fluxo.Documentos, fluxo.Correcoes, fluxo.Permissao), fluxo.Envios),
            new PreparacaoDaAvaliacaoDaInscricao(fluxo.Geo), fluxo.Enderecos);
        Result<InscricaoDto> resultado = await resposta.ResponderAsync(pedido, CancellationToken.None);
        Conferir(resultado, "candidato", raiz && alterado, maiorGravado);
        Conferir(resultado, "membro", !raiz && alterado, maiorGravado);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, false, false)]
    public async Task Ler_CorrecaoDaFamilia_UsaCalculosDoEnvio(bool raiz, bool alterado, bool maiorGravado)
    {
        Cenario cenario = await CriarAsync();
        cenario.GravarCalculosDistintos(maiorGravado);
        PedidoDoRascunho pedido = await PedidoAsync(cenario, raiz, alterado);
        FluxoDaInscricaoDeTeste fluxo = new() { Processos = cenario.Processos, Codecs = cenario.Codecs };
        fluxo.Correcoes.ObterDaInscricaoAsync(cenario.Inscricao.Id, Arg.Any<CancellationToken>()).Returns(pedido.Correcoes!);
        Result<InscricaoDto> resultado = await fluxo.Leitura.LerAsync(cenario.Inscricao, CancellationToken.None);
        Conferir(resultado, "candidato", raiz && alterado, maiorGravado);
        Conferir(resultado, "membro", !raiz && alterado, maiorGravado);
    }

    private static Task<Cenario> CriarAsync() => CenarioComMembroEnviadoAsync(Exigencias,
        [new(IdadeDoMembro.Idade, new DateOnly(2025, 1, 29), null), new(IdadeDoMembro.Maioridade, new DateOnly(2025, 1, 29), null)]);

    private static Task<PedidoDoRascunho> PedidoAsync(Cenario cenario, bool raiz, bool alterado) =>
        cenario.PedidoComCorrecaoAsync(raiz && alterado ? "2009-01-01" : "2000-01-01", !raiz && alterado ? "2009-01-01" : "2000-01-01");

    private static void Conferir(Result<InscricaoDto> resultado, string pessoa, bool alterado, bool maiorGravado)
    {
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        string[] documentos = [.. resultado.Value!.Avaliacao.Documentos.Fases.SelectMany(static f => f.Documentos)
            .Where(d => d.OcorrenciaId == pessoa).Select(static d => d.TipoDocumentoCodigo)];
        documentos.Should().Contain(alterado ? "IDADE_18" : "IDADE_42");
        documentos.Should().NotContain(alterado ? "IDADE_42" : "IDADE_18");
        documentos.Should().Contain(alterado || maiorGravado ? "MAIOR" : "MENOR");
        documentos.Should().NotContain(alterado || maiorGravado ? "MENOR" : "MAIOR");
    }

    private static (IReadOnlyList<DocumentoExigido>, IReadOnlyList<RegraDeComprovacao>) Exigencias(ProcessoSeletivo processo)
    {
        Guid fase = processo.CronogramaFases.First(static f => f.ColetaInscricao).Id;
        DocumentoExigido[] documentos = [
            DocumentoCondicional(fase, "IDADE_18", IdadeDoMembro.Idade, JsonSerializer.SerializeToElement(18)),
            DocumentoCondicional(fase, "IDADE_42", IdadeDoMembro.Idade, JsonSerializer.SerializeToElement(42)),
            DocumentoCondicional(fase, "MAIOR", IdadeDoMembro.Maioridade, JsonSerializer.SerializeToElement(true)),
            DocumentoCondicional(fase, "MENOR", IdadeDoMembro.Maioridade, JsonSerializer.SerializeToElement(false))];
        return (documentos, [.. documentos.Select((d, i) => RegraDeComprovacao.CriarRegraDeDocumento(d, i, grupoDoFormularioParaRepeticao: "FAMILIA").Value!)]);
    }
}
