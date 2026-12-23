namespace Unifesspa.UniPlus.Ingresso.Application.UnitTests;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

using static CenarioDaProposta;

public sealed class PublicacaoDaChamadaTests
{
    private readonly CenarioDaProposta _cenario = new();
    private readonly IChamadaRepository _chamadas = Substitute.For<IChamadaRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private Chamada? _gravada;

    public PublicacaoDaChamadaTests()
    {
        ComFormulariosSemPrazo();
        _chamadas.When(repositorio => repositorio.AdicionarAsync(Arg.Any<Chamada>(), Arg.Any<CancellationToken>()))
            .Do(chamada => _gravada = chamada.Arg<Chamada>());
    }

    [Fact(DisplayName = "Publica a lista consultada, com o ato do resultado, a versão lida e o tipo de cada convocação")]
    public async Task Publicar_ListaConsultada_GravaAChamada()
    {
        ClassificacaoDefinitiva classificacao = Classificacao();
        _cenario.ComResultado(classificacao);

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(Comando(await ResumoConsultadoAsync()));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.TotalDeConvocados.Should().Be(3);
        resultado.Value.DataPublicacao.Should().Be(Agora);
        _gravada!.AtoDaClassificacaoId.Should().Be(classificacao.AtoId);
        _gravada.VersaoConfiguracaoId.Should().Be(_cenario.Versao);
        _gravada.Convocacoes.Select(Gravada).Should().BeEquivalentTo(Esperadas);
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Sem o resumo da lista consultada a publicação recusa e não grava")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0000000000000000000000000000000000000000000000000000000000000000")]
    public async Task Publicar_ResumoAusenteOuOutro_Recusa(string? resumo)
    {
        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(Comando(resumo));

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ChamadaErrorCodes.PropostaMudou);
        await NaoGravouAsync();
    }

    [Theory(DisplayName = "O que mudou depois da consulta impede publicar o que não foi visto")]
    [InlineData("outro-ato", ChamadaErrorCodes.PropostaMudou)]
    [InlineData("sem-definitivo", ChamadaErrorCodes.ClassificacaoNaoPublicada)]
    [InlineData("edital-retificado", ChamadaErrorCodes.PropostaMudou)]
    [InlineData("numero-usado", ChamadaErrorCodes.NumeroJaUsado)]
    public async Task Publicar_MudouDepoisDaConsulta_Recusa(string mudanca, string esperado)
    {
        string resumo = await ResumoConsultadoAsync();
        Mudar(mudanca);

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(Comando(resumo));

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(esperado);
        await NaoGravouAsync();
    }

    [Fact(DisplayName = "Soma as recusas da fase, do número e do período, sem ler o resultado nem os formulários")]
    public async Task Publicar_FaseSemChamadas_SomaNaOrdemSemLerOResultado()
    {
        _cenario.NaFase(organizadaEmChamadas: false);

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(Comando(null) with { Numero = 0, FimDoEnvio = Agora });

        Recusas(resultado).Should().Equal(
            (null, ChamadaErrorCodes.FaseSemChamadas),
            ("numero", ChamadaErrorCodes.NumeroInvalido),
            ("fimDoEnvio", ChamadaErrorCodes.PeriodoInvalido));
        _cenario.Classificacoes.ReceivedCalls().Should().BeEmpty();
        await _cenario.Fases.DidNotReceiveWithAnyArgs().FormulariosSemPrazoDeEnvioAsync(default, default, default, default, default);
        await NaoGravouAsync();
    }

    [Fact(DisplayName = "Número inválido, período inválido e resultado não publicado saem juntos, nesta ordem")]
    public async Task Publicar_NumeroEPeriodoInvalidosSemResultado_SomaNaOrdem()
    {
        _cenario.SemResultado(SituacaoDoDefinitivo.SemDefinitivo);

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(Comando(null) with { Numero = 0, FimDoEnvio = Agora });

        Recusas(resultado).Should().Equal(
            ("numero", ChamadaErrorCodes.NumeroInvalido),
            ("fimDoEnvio", ChamadaErrorCodes.PeriodoInvalido),
            (null, ChamadaErrorCodes.ClassificacaoNaoPublicada));
    }

    [Fact(DisplayName = "Formulário sem prazo, resultado não publicado e lista de espera saem juntos, nesta ordem")]
    public async Task Publicar_SegundaChamadaSemResultado_SomaNaOrdem()
    {
        _cenario.SemResultado(SituacaoDoDefinitivo.SemDefinitivo);
        ComFormulariosSemPrazo(new FormularioSemPrazoDeEnvio("Habilitação", LimiteDoEnvio.Fim));

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(Comando(null) with { Numero = 2 });

        Recusas(resultado).Should().Equal(
            ("inicioDoEnvio", ChamadaErrorCodes.FormularioSemPrazo),
            (null, ChamadaErrorCodes.ClassificacaoNaoPublicada),
            (null, ChamadaErrorCodes.ListaDeEsperaIndisponivel));
    }

    [Fact(DisplayName = "Resultado sem ninguém nas vagas recusa junto com o formulário")]
    public async Task Publicar_SemClassificado_SomaAoFormulario()
    {
        _cenario.ComResultado(Classificacao() with { ClassificadosNasVagas = [] });
        ComFormulariosSemPrazo(new FormularioSemPrazoDeEnvio("Habilitação", LimiteDoEnvio.Inicio));

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(Comando(null));

        Recusas(resultado).Should().Equal(
            ("fimDoEnvio", ChamadaErrorCodes.FormularioSemPrazo),
            (null, ChamadaErrorCodes.ListaVazia));
    }

    [Theory(DisplayName = "Formulário obrigatório sem prazo recusa no limite do envio que o resolve, ainda que o resumo confira")]
    [InlineData(LimiteDoEnvio.Fim, "inicioDoEnvio")]
    [InlineData(LimiteDoEnvio.Inicio, "fimDoEnvio")]
    public async Task Publicar_FormularioSemPrazo_RecusaComOTitulo(LimiteDoEnvio limite, string campo)
    {
        string resumo = await ResumoConsultadoAsync();
        ComFormulariosSemPrazo(new FormularioSemPrazoDeEnvio("Habilitação", limite));

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(Comando(resumo));

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be(campo);
        recusa.Error.Code.Should().Be(ChamadaErrorCodes.FormularioSemPrazo);
        recusa.Error.Message.Should().Contain("«Habilitação»");
        await NaoGravouAsync();
    }

    [Fact(DisplayName = "Número já usado na fase recusa sozinho, sem ler o resultado")]
    public async Task Publicar_NumeroUsado_RecusaSozinho()
    {
        _chamadas.ExisteNumeroAsync(Processo, Arg.Any<ChaveLocal>(), 1, Arg.Any<CancellationToken>()).Returns(true);

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(Comando(null) with { FimDoEnvio = Agora });

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ChamadaErrorCodes.NumeroJaUsado);
        _cenario.Classificacoes.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Fase ausente da versão vigente devolve a recusa da leitura, sem ler o resultado")]
    public async Task Publicar_FaseInexistente_DevolveARecusaDaLeitura()
    {
        DomainError recusa = new("Processo.NaoEncontrado", "Não encontrado.");
        _cenario.Fases.LerAsync(Processo, Fase, Agora, Arg.Any<CancellationToken>())
            .Returns(Result<FaseNaVersaoVigente>.Failure(recusa));

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(Comando(null));

        resultado.Error.Should().Be(recusa);
        _cenario.Classificacoes.ReceivedCalls().Should().BeEmpty();
    }

    private static readonly (Guid, int, string, TipoDaConvocacao)[] Esperadas =
    [
        (TerceiraInscricao, 1, "AC", TipoDaConvocacao.Vaga),
        (PrimeiraInscricao, 1, "AC", TipoDaConvocacao.Vaga),
        (SegundaInscricao, 2, "LB_PPI", TipoDaConvocacao.Vaga),
    ];

    private static PublicarChamadaCommand Comando(string? resumo) =>
        new(Processo, Fase, 1, Agora.AddDays(3), Agora.AddDays(8), resumo);

    private static (Guid, int, string, TipoDaConvocacao) Gravada(Convocacao convocacao) => (
        convocacao.InscricaoId, convocacao.Posicao, convocacao.GrupoDeVagasDeOrigem.Modalidade.Codigo, convocacao.Tipo);

    private static IEnumerable<(string?, string)> Recusas(Result<ChamadaPublicadaDto> resultado) =>
        resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code));

    private void Mudar(string mudanca)
    {
        Action aplicar = mudanca switch
        {
            "outro-ato" => () => _cenario.ComResultado(Classificacao()),
            "sem-definitivo" => () => _cenario.SemResultado(SituacaoDoDefinitivo.SemDefinitivo),
            "edital-retificado" => Retificar,
            _ => PublicarPorOutraPessoa,
        };
        aplicar();
    }

    private void Retificar()
    {
        _cenario.Versao = Guid.CreateVersion7();
        _cenario.NaFase(organizadaEmChamadas: true);
    }

    private void PublicarPorOutraPessoa() =>
        _chamadas.ExisteNumeroAsync(Processo, Arg.Any<ChaveLocal>(), 1, Arg.Any<CancellationToken>()).Returns(true);

    // O resumo vem da própria consulta: é o caminho que quem publica percorre.
    private async Task<string> ResumoConsultadoAsync()
    {
        ConsultaDaProposta consulta = new(_cenario.Fases, _chamadas, Montagem(), Relogio());
        Result<PropostaDaChamadaDto> proposta = await consulta.ObterAsync(
            new PedidoDaProposta(Processo, Fase, 1), CancellationToken.None);

        return proposta.Value!.ResumoDaProposta;
    }

    private Task<Result<ChamadaPublicadaDto>> PublicarAsync(PublicarChamadaCommand comando) =>
        new PublicacaoDaChamada(_cenario.Fases, Montagem(), _chamadas, _unitOfWork, Relogio())
            .PublicarAsync(comando, CancellationToken.None);

    private MontagemDaProposta Montagem() => new(_cenario.Fases, _cenario.Classificacoes);

    private static FakeTimeProvider Relogio() => new(Agora);

    private async Task NaoGravouAsync()
    {
        await _chamadas.DidNotReceive().AdicionarAsync(Arg.Any<Chamada>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private void ComFormulariosSemPrazo(params FormularioSemPrazoDeEnvio[] formularios) =>
        _cenario.Fases.FormulariosSemPrazoDeEnvioAsync(default, default, default, default, default)
            .ReturnsForAnyArgs(Result<IReadOnlyList<FormularioSemPrazoDeEnvio>>.Success(formularios));
}
