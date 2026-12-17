namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.OfertasCurso;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class AtualizarOfertaCursoVagasAbaixoDasTurmasTests
{
    private readonly IOfertaCursoRepository _repository = Substitute.For<IOfertaCursoRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private OfertaCurso OfertaComTurmaDe30Vagas()
    {
        OfertaCurso oferta = OfertaComTurmasDeTeste.Oferta(60);
        OfertaComTurmasDeTeste.Cadastrada(oferta, OfertaComTurmasDeTeste.Dados(vagas: 30));
        _repository.ObterComTurmasParaAlterarAsync(oferta.Id, Arg.Any<CancellationToken>()).Returns(oferta);

        return oferta;
    }

    private Task<Result> Atualizar(OfertaCurso oferta, int? vagasAnuais, string codigo = "MED_BACHARELADO_MARABA", string? identificador = "2876500") =>
        AtualizarOfertaCursoCommandHandler.Handle(
            new AtualizarOfertaCursoCommand(
                oferta.Id, codigo, "REGULAR", RegimeDeFuncionamento: "EXTENSIVO", RegimeDeTurno: "REGULAR", Turnos: ["MATUTINO"],
                FormatoPedagogico: "PRESENCIAL", CodigoEmec: "123456", CodigoNoSistemaAcademico: "MED-01",
                IdentificadorDoCursoNoSistemaAcademico: identificador, VagasAnuaisAutorizadas: vagasAnuais),
            _repository, _unitOfWork, CancellationToken.None);

    [Fact(DisplayName = "Baixar as vagas anuais para 29 com turma de 30 é recusado no campo vagasAnuaisAutorizadas")]
    public async Task Handle_VagasAbaixoDaSoma_Recusa()
    {
        OfertaCurso oferta = OfertaComTurmaDe30Vagas();

        Result resultado = await Atualizar(oferta, 29);

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("vagasAnuaisAutorizadas");
        resultado.Errors[0].Error.Code.Should().Be(OfertaCursoErrorCodes.VagasAnuaisAbaixoDasTurmas);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Vagas anuais iguais à soma, acima dela ou sem limite são aceitas")]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(null)]
    public async Task Handle_VagasNaoAbaixoDaSoma_Aceita(int? vagasAnuais)
    {
        OfertaCurso oferta = OfertaComTurmaDe30Vagas();

        Result resultado = await Atualizar(oferta, vagasAnuais);

        resultado.IsSuccess.Should().BeTrue();
        oferta.VagasAnuaisAutorizadas.Should().Be(vagasAnuais);
    }

    [Fact(DisplayName = "O identificador do curso no sistema acadêmico é gravado na alteração")]
    public async Task Handle_GravaOIdentificadorDoCurso()
    {
        OfertaCurso oferta = OfertaComTurmaDe30Vagas();

        await Atualizar(oferta, 60, identificador: "2876500");

        oferta.IdentificadorDoCursoNoSistemaAcademico.Should().Be("2876500");
    }

    [Fact(DisplayName = "Identificador do curso com mais de 50 caracteres é recusado no campo e vem antes da recusa das vagas")]
    public async Task Handle_IdentificadorLongoEVagasBaixas_CampoAntesDasVagas()
    {
        OfertaCurso oferta = OfertaComTurmaDe30Vagas();

        Result resultado = await Atualizar(oferta, 29, identificador: new string('9', 51));

        resultado.Errors.Select(static erro => erro.Field).Should().Equal("identificadorDoCursoNoSistemaAcademico", "vagasAnuaisAutorizadas");
    }

    [Fact(DisplayName = "Campo inválido, vagas abaixo da soma e código em uso voltam juntos, nessa ordem")]
    public async Task Handle_CampoInvalidoVagasAbaixoDaSomaECodigoEmUso_RecusasNessaOrdem()
    {
        OfertaCurso oferta = OfertaComTurmaDe30Vagas();
        _repository.CodigoExisteEntreVivosAsync("OUTRA_OFERTA", oferta.Id, Arg.Any<CancellationToken>()).Returns(true);

        Result resultado = await Atualizar(oferta, 29, codigo: "OUTRA_OFERTA", identificador: new string('9', 51));

        resultado.Errors.Select(static erro => erro.Field).Should().Equal(
            "identificadorDoCursoNoSistemaAcademico", "vagasAnuaisAutorizadas", "codigo");
    }
}
