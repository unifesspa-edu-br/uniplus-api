namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static EditalComDocumentoPorPessoaDeTeste;

/// <summary>
/// O envio do formulário da chamada com documentos exigidos: conforme a profissão e a residência da inscrição, e de cada
/// pessoa da família informada no formulário.
/// </summary>
public sealed class DocumentosNoEnvioDoFormularioTests
{
    private readonly VersaoComEnderecoEDocumentos _versao = new();
    private readonly CenarioDoEnvioDoFormulario _cenario;

    public DocumentosNoEnvioDoFormularioTests()
    {
        _cenario = new CenarioDoEnvioDoFormulario(_versao.Lida);
        _cenario.Convocacao.EnviadoNaInscricao = CenarioDoRascunhoDaConvocacao.Gravado([],
            calculados: CenarioDoRascunhoDaConvocacao.Resposta(VersaoComEnderecoEDocumentos.UfDeResidencia, "PA"));
        Responder("Professora");
    }

    [Fact(DisplayName = "O documento obrigatório que falta é recusado; anexado e verificado, vai ao envio e ao comprovante")]
    public async Task Handle_DocumentoDaResidencia_FaltaEDepoisVai()
    {
        await RecusaAsync(InscricaoErrorCodes.DocumentoObrigatorioAusente);
        ArquivoDaApresentacao arquivo = _cenario.Anexar(_versao.DaResidencia);

        Result<EnvioRegistrado> enviado = await _cenario.EnviarAsync();

        enviado.IsSuccess.Should().BeTrue(enviado.Error?.Message);
        await _cenario.Vinculo.Received(1).VincularAsync(
            Arg.Is<DocumentosDoEnvio>(d => d.ArquivosAceitos.SetEquals(new[] { arquivo.Id })), Arg.Any<CancellationToken>());
        await _cenario.Comprovantes.Received(1).AdicionarComprovanteAsync(
            Arg.Is<ComprovanteInscricao>(c => c.Documentos.Single(d => d.ExigenciaId == _versao.DaResidencia.Id).Arquivos.Count == 1), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O documento obrigatório em verificação pede para esperar, e o facultativo não impede o envio")]
    public async Task Handle_EmVerificacao_SoOObrigatorioImpede()
    {
        _cenario.Anexar(_versao.Laudo, verificado: false);
        _cenario.Anexar(_versao.DaResidencia, verificado: false);
        await RecusaAsync(InscricaoErrorCodes.DocumentoObrigatorioEmVerificacao);

        _cenario.Anexar(_versao.DaResidencia);

        (await _cenario.EnviarAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O facultativo em verificação aparece pendente no comprovante da convocação")]
    public async Task Handle_FacultativoEmVerificacao_ComprovantePendente()
    {
        _cenario.Anexar(_versao.Laudo, verificado: false);
        _cenario.Anexar(_versao.DaResidencia);

        (await _cenario.EnviarAsync()).IsSuccess.Should().BeTrue();

        await _cenario.Comprovantes.Received(1).AdicionarComprovanteAsync(
            Arg.Is<ComprovanteInscricao>(c => c.Documentos.Single(d => d.ExigenciaId == _versao.Laudo.Id).Situacao == SituacaoDoDocumento.Pendente.Codigo()), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Com o Geo fora do ar e nada mais a corrigir, o envio responde que o Geo não atende")]
    public async Task Handle_GeoForaDoAr_SoAIndisponibilidade()
    {
        _cenario.Anexar(_versao.DaResidencia);
        _cenario.Geo = GeoForaDoAr();

        await RecusaAsync(ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel);
    }

    [Fact(DisplayName = "Com o Geo fora do ar e outra recusa, sai só a outra")]
    public async Task Handle_GeoForaDoArComOutraRecusa_SaiAOutra()
    {
        _cenario.Anexar(_versao.DaResidencia);
        _cenario.Geo = GeoForaDoAr();
        Responder("Pescadora");

        await RecusaAsync(InscricaoErrorCodes.DocumentoObrigatorioAusente);
    }

    [Fact(DisplayName = "A pergunta obrigatória sem resposta que decide uma exigência gera uma recusa só, a da pergunta")]
    public async Task Handle_PerguntaQueDecideAExigenciaSemResposta_UmaRecusaSo()
    {
        _cenario.Anexar(_versao.DaResidencia);
        Responder(null);

        FieldError recusa = (await _cenario.EnviarAsync()).Errors.Should().ContainSingle().Subject;

        (recusa.Field, recusa.Error.Code).Should().Be((CenarioDoRascunhoDaConvocacao.Dado, InscricaoErrorCodes.ItemObrigatorioAusente));
    }

    [Fact(DisplayName = "Com a residência e o RG de Marina, a chamada recusa por Otávio; com a CNH dele, aceita")]
    public async Task Handle_DocumentoPorPessoa_RecusaQuemFaltaEDepoisAceita()
    {
        (CenarioDoEnvioDoFormulario cenario, EditalComDocumentoPorPessoaDeTeste edital) = NaConvocacao();
        cenario.Anexar(edital.Residencia);
        cenario.Anexar(edital.Rg, daPessoa: (Grupo, Marina));
        Sequencia((await cenario.EnviarAsync()).Errors).Should().Equal(edital.FaltaDe(Otavio));

        cenario.Anexar(edital.Cnh, daPessoa: (Grupo, Otavio));
        Result<EnvioRegistrado> enviado = await cenario.EnviarAsync();

        enviado.IsSuccess.Should().BeTrue(enviado.Error?.Message);
    }

    [Fact(DisplayName = "As faltas da residência e de cada pessoa saem juntas das demais recusas da chamada, nesta ordem")]
    public async Task Handle_FaltasDaFamilia_SaemJuntasDasDemaisNaOrdem()
    {
        (CenarioDoEnvioDoFormulario cenario, EditalComDocumentoPorPessoaDeTeste edital) = NaConvocacao();
        cenario.Convocacao.Recebido = new(CenarioDoRascunhoDaConvocacao.Resposta("CPF", PersonasDeTeste.KevinCarvalho.Valor), Pessoas());

        Sequencia((await cenario.EnviarAsync()).Errors).Should().Equal(
            ("CPF", InscricaoErrorCodes.DadoForaDoFormulario, "Este campo não pertence ao formulário desta inscrição."),
            ("CPF", InscricaoErrorCodes.CpfDiferenteDoDono, "O CPF informado tem de ser o do titular da conta."),
            edital.FaltaDaResidencia,
            edital.FaltaDe(Marina),
            edital.FaltaDe(Otavio),
            (CenarioDoRascunhoDaConvocacao.Dado, InscricaoErrorCodes.ItemObrigatorioAusente, "O item 'PROFISSAO' é obrigatório e está sem resposta."));
    }

    private static IConferenciaEnderecoGeo GeoForaDoAr()
    {
        DomainError indisponivel = new(ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel, "fora do ar");
        IConferenciaEnderecoGeo geo = Substitute.For<IConferenciaEnderecoGeo>();
        geo.ResolverCepAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Result<CepResolvido>.Failure(indisponivel));
        geo.ConferirMunicipioAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Result<string>.Failure(indisponivel));
        return geo;
    }

    private void Responder(string? profissao)
    {
        Dictionary<string, JsonElement> respostas = new(StringComparer.Ordinal)
        {
            [VersaoComEnderecoEDocumentos.Endereco] = VersaoComEnderecoEDocumentos.EnderecoNoPara(),
        };
        if (profissao is not null)
        {
            respostas[CenarioDoRascunhoDaConvocacao.Dado] = JsonSerializer.SerializeToElement(profissao);
        }

        _cenario.Convocacao.Recebido = new(respostas);
    }

    private async Task RecusaAsync(params string[] codigos) =>
        (await _cenario.EnviarAsync()).Errors.Select(static e => e.Error.Code).Should().Equal(codigos);
}
