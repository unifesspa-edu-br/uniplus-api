namespace Unifesspa.UniPlus.Ingresso.Application.UnitTests;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class PublicacaoDaChamadaTests
{
    private static readonly DateTimeOffset Agora = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Processo = Guid.NewGuid();
    private static readonly Guid Fase = Guid.NewGuid();
    private static readonly Guid Curso = Guid.NewGuid();
    private static readonly Guid CursoNaoEscolhido = Guid.NewGuid();
    private static readonly Guid CursoRetiradoDoEdital = Guid.NewGuid();
    private static readonly InscricaoAConvocar Inscricao = new(Guid.NewGuid(), new HashSet<Guid> { Curso });

    private readonly IFaseNaVersaoVigente _fases = Substitute.For<IFaseNaVersaoVigente>();
    private readonly IInscricoesAConvocar _inscricoes = Substitute.For<IInscricoesAConvocar>();
    private readonly IChamadaRepository _chamadas = Substitute.For<IChamadaRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    public PublicacaoDaChamadaTests()
    {
        NaFase(organizadaEmChamadas: true);
        ComFormulariosSemPrazo();
        _inscricoes.PorNumerosAsync(Processo, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, InscricaoAConvocar>
            {
                ["1001"] = Inscricao,
                ["1002"] = new(Guid.NewGuid(), new HashSet<Guid> { CursoRetiradoDoEdital }),
            });
    }

    [Fact(DisplayName = "Publica a chamada com a lista, a versão lida e a cópia da oferta")]
    public async Task Publicar_ListaValida_GravaAChamada()
    {
        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(Comando(Convocado()));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.TotalDeConvocados.Should().Be(1);
        resultado.Value.DataPublicacao.Should().Be(Agora);
        await _chamadas.Received(1).AdicionarAsync(
            Arg.Is<Chamada>(c => c.Convocacoes.Single().InscricaoId == Inscricao.Id), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Soma as recusas da fase, da chamada e da lista, nesta ordem, e não grava")]
    public async Task Publicar_VariasRecusas_SomaNaOrdem()
    {
        NaFase(organizadaEmChamadas: false);

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(ComandoComTudoErrado());

        resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(RecusasEsperadas);
        resultado.Errors.Should().NotContain(recusa => recusa.Error.Message.Contains("9999", StringComparison.Ordinal));
        await _chamadas.DidNotReceive().AdicionarAsync(Arg.Any<Chamada>(), Arg.Any<CancellationToken>());
        await _fases.DidNotReceiveWithAnyArgs().FormulariosSemPrazoDeEnvioAsync(default, default, default, default, default);
    }

    [Fact(DisplayName = "Lista vazia é recusada")]
    public async Task Publicar_SemConvocados_Recusa()
    {
        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(Comando());

        resultado.Errors.Select(recusa => recusa.Error.Code).Should().Equal(ChamadaErrorCodes.ListaVazia);
    }

    [Theory(DisplayName = "Formulário obrigatório sem prazo recusa no limite do envio que o resolve")]
    [InlineData(LimiteDoEnvio.Fim, "inicioDoEnvio")]
    [InlineData(LimiteDoEnvio.Inicio, "fimDoEnvio")]
    public async Task Publicar_FormularioSemPrazo_RecusaComOTitulo(LimiteDoEnvio limite, string campo)
    {
        ComFormulariosSemPrazo(new FormularioSemPrazoDeEnvio("Habilitação", limite));

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(Comando(Convocado()));

        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be(campo);
        recusa.Error.Code.Should().Be(ChamadaErrorCodes.FormularioSemPrazo);
        recusa.Error.Message.Should().Contain("«Habilitação»");
    }

    [Fact(DisplayName = "Número já usado na fase recusa sozinho, sem conferir a lista")]
    public async Task Publicar_NumeroUsado_RecusaSozinho()
    {
        _chamadas.ExisteNumeroAsync(Processo, Arg.Any<ChaveLocal>(), 1, Arg.Any<CancellationToken>()).Returns(true);

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(Comando());

        resultado.Error!.Code.Should().Be(ChamadaErrorCodes.NumeroJaUsado);
        resultado.Errors.Should().ContainSingle();
        await _inscricoes.DidNotReceiveWithAnyArgs().PorNumerosAsync(default, default!);
    }

    [Fact(DisplayName = "Fase ausente da versão vigente devolve a recusa da leitura")]
    public async Task Publicar_FaseInexistente_DevolveARecusaDaLeitura()
    {
        DomainError recusa = new("Processo.NaoEncontrado", "Não encontrado.");
        _fases.LerAsync(Processo, Fase, Agora, Arg.Any<CancellationToken>())
            .Returns(Result<FaseNaVersaoVigente>.Failure(recusa));

        Result<ChamadaPublicadaDto> resultado = await PublicarAsync(Comando(Convocado()));

        resultado.Error.Should().Be(recusa);
    }

    private static readonly (string?, string)[] RecusasEsperadas =
    [
        (null, ChamadaErrorCodes.FaseSemChamadas),
        ("numero", ChamadaErrorCodes.NumeroInvalido),
        ("fimDoEnvio", ChamadaErrorCodes.PeriodoInvalido),
        ("convocados[1].numeroInscricao", ConvocacaoErrorCodes.InscricaoNaoEncontrada),
        ("convocados[2].numeroInscricao", ConvocacaoErrorCodes.InscricaoRepetida),
        ("convocados[1].posicao", ConvocacaoErrorCodes.PosicaoInvalida),
        ("convocados[2].ofertaCursoId", ConvocacaoErrorCodes.OfertaForaDaInscricao),
        ("convocados[3].ofertaCursoId", ConvocacaoErrorCodes.OfertaForaDoEdital),
        ("convocados[0].modalidadeCodigo", ConvocacaoErrorCodes.ModalidadeForaDaOferta),
    ];

    // O segundo não tem inscrição; o terceiro repete o primeiro e aponta um curso não escolhido; o curso do quarto saiu do edital.
    private static PublicarChamadaCommand ComandoComTudoErrado() => Comando(
        Convocado() with { ModalidadeCodigo = "OUTRA" },
        Convocado() with { NumeroInscricao = "9999", Posicao = 0 },
        Convocado() with { OfertaCursoId = CursoNaoEscolhido },
        Convocado() with { NumeroInscricao = "1002", OfertaCursoId = CursoRetiradoDoEdital }) with
    { Numero = 0, FimDoEnvio = Agora };

    private static ConvocadoInformado Convocado() => new("1001", Curso, "AC", 1);

    private static PublicarChamadaCommand Comando(params ConvocadoInformado[] convocados) =>
        new(Processo, Fase, 1, Agora.AddDays(1), Agora.AddDays(5), convocados);

    private Task<Result<ChamadaPublicadaDto>> PublicarAsync(PublicarChamadaCommand comando) =>
        new PublicacaoDaChamada(_fases, _inscricoes, _chamadas, _unitOfWork, new FakeTimeProvider(Agora))
            .PublicarAsync(comando, CancellationToken.None);

    private void NaFase(bool organizadaEmChamadas)
    {
        // A modalidade não informa vaga: basta a oferta declará-la.
        OfertaNaVersaoVigente[] ofertas =
        [
            new(Curso, new CopiaDaOfertaDeCursoDeTeste().Construir(), [new ModalidadeNaOferta("AC", "Ampla concorrência")]),
        ];
        _fases.LerAsync(Processo, Fase, Agora, Arg.Any<CancellationToken>()).Returns(Result<FaseNaVersaoVigente>.Success(
            new FaseNaVersaoVigente(ChaveLocal.Criar("habilitacao").Value, organizadaEmChamadas, Guid.NewGuid(), ofertas)));
    }

    private void ComFormulariosSemPrazo(params FormularioSemPrazoDeEnvio[] formularios) =>
        _fases.FormulariosSemPrazoDeEnvioAsync(default, default, default, default, default)
            .ReturnsForAnyArgs(Result<IReadOnlyList<FormularioSemPrazoDeEnvio>>.Success(formularios));
}
