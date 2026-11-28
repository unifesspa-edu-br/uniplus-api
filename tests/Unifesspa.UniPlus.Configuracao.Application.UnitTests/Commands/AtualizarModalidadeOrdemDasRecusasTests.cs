namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Predicados;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A ordem das conferências da atualização: modalidade inexistente, guarda do catálogo legal fixo e, por último,
/// todas as recusas somadas na mesma resposta.
/// </summary>
public sealed class AtualizarModalidadeOrdemDasRecusasTests
{
    private const string NomeDeOutraModalidade = "Nome de outra modalidade";

    private static readonly IReadOnlyList<IReadOnlyList<CondicaoDoPredicadoInput>> Incondicional = [];

    private readonly IModalidadeRepository _repository = Substitute.For<IModalidadeRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IFatoCandidatoRepository _fatoRepository = Substitute.For<IFatoCandidatoRepository>();
    private readonly IPrecedenciaFaseRepository _precedenciaRepository = Substitute.For<IPrecedenciaFaseRepository>();

    private Task<Result> Atualizar(AtualizarModalidadeCommand comando) =>
        AtualizarModalidadeCommandHandler.Handle(
            comando, _repository, _fatoRepository, _precedenciaRepository, _unitOfWork, CancellationToken.None);

    private Modalidade ExistenteNoRepositorio(string codigo)
    {
        Modalidade existente = Modalidade.Criar(codigo, new DeclaracaoDaModalidade(
                ModalidadesDeTeste.Nome, "Ampla", "AMPLA", "RESTANTE_DAS_VAGAS_OFERTADAS", null, null, null, null, null,
                PredicadoDnf.CriarDeCondicoesAgrupadas([]).Value!, null, null))
            .Value!;
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);

        return existente;
    }

    private Modalidade ExistenteComNomeEReferenciasDeOutraModalidade()
    {
        Modalidade existente = ExistenteNoRepositorio("PSVR_AMPLA");
        _repository.NomeExisteEntreVivosAsync(NomeDeOutraModalidade, existente.Id, Arg.Any<CancellationToken>()).Returns(true);
        _repository.CodigosVivosExistemAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(false);

        return existente;
    }

    private static IEnumerable<(string? Campo, string Codigo)> Recusas(Result resultado) =>
        resultado.Errors.Select(static e => (e.Field, e.Error.Code));

    [Fact(DisplayName = "Id inexistente com corpo inválido devolve só a modalidade não encontrada")]
    public async Task Handle_IdInexistenteComCorpoInvalido_DevolveSo404()
    {
        Guid id = Guid.CreateVersion7();
        _repository.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns((Modalidade?)null);
        var comando = new AtualizarModalidadeCommand(id, Nome: null, NaturezaLegal: "XPTO", RegraDeAplicabilidade: [[]]);

        Result resultado = await Atualizar(comando);

        Recusas(resultado).Should().Equal((null, ModalidadeErrorCodes.NaoEncontrada));
        resultado.Error!.Code.Should().Be(ModalidadeErrorCodes.NaoEncontrada);
        await _repository.DidNotReceive().NomeExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _fatoRepository.DidNotReceive().ListarTodosAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Legal fixa com a estrutura alterada e o nome recusado devolve só a guarda")]
    public async Task Handle_LegalFixaComEstruturaAlteradaENomeRecusado_DevolveSoAGuarda()
    {
        Modalidade existente = ExistenteNoRepositorio("LB_PPI");
        var comando = new AtualizarModalidadeCommand(
            existente.Id, Nome: new string('a', 201), NaturezaLegal: "ACAO_AFIRMATIVA", RegraDeAplicabilidade: Incondicional);

        Result resultado = await Atualizar(comando);

        Recusas(resultado).Should().Equal((null, ModalidadeErrorCodes.EstruturaProtegidaNaoEditavel));
        resultado.Error!.Code.Should().Be(ModalidadeErrorCodes.EstruturaProtegidaNaoEditavel);
        await _fatoRepository.DidNotReceive().ListarTodosAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private static AtualizarModalidadeCommand ComandoComTodasAsRecusas(Guid id) => new(
        id, Nome: NomeDeOutraModalidade, Descricao: new string('a', 301), NaturezaLegal: "AMPLA",
        ComposicaoVagas: "RETIRADA_DE_OUTRA_MODALIDADE", ComposicaoOrigem: "XPTO",
        Remanejamento: new("DESTINO_UNICO", Destino: "AC"), RegraDeAplicabilidade: [[]]);

    [Fact(DisplayName = "Modalidade comum soma campo, regra malformada, coerência, referência inexistente e nome repetido, nessa ordem")]
    public async Task Handle_ModalidadeComum_SomaTodasAsRecusasNaOrdem()
    {
        Modalidade existente = ExistenteComNomeEReferenciasDeOutraModalidade();

        Result resultado = await Atualizar(ComandoComTodasAsRecusas(existente.Id));

        Recusas(resultado).Should().Equal(
            ("descricao", ModalidadeErrorCodes.DescricaoTamanho),
            ("regraDeAplicabilidade[0]", "ClausulaDnf.ClausulaVazia"),
            ("remanejamento.regra", ModalidadeErrorCodes.NaturezaRemanejamentoIncoerente),
            ("composicaoOrigem", ModalidadeErrorCodes.ReferenciaInexistenteOuInativa),
            ("remanejamento.destino", ModalidadeErrorCodes.ReferenciaInexistenteOuInativa),
            ("nome", ModalidadeErrorCodes.NomeJaExiste));
        resultado.Error!.Code.Should().Be(ModalidadeErrorCodes.DescricaoTamanho);
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Legal fixa com campo da estrutura recusado não decide pela guarda e soma a recusa do campo")]
    public async Task Handle_LegalFixaComCampoEstruturalRecusado_SomaARecusaDoCampo()
    {
        Modalidade existente = ExistenteNoRepositorio("LB_PPI");
        var comando = new AtualizarModalidadeCommand(
            existente.Id, Nome: ModalidadesDeTeste.Nome, Descricao: new string('a', 301), NaturezaLegal: "XPTO", RegraDeAplicabilidade: Incondicional);

        Result resultado = await Atualizar(comando);

        Recusas(resultado).Should().Equal(
            ("descricao", ModalidadeErrorCodes.DescricaoTamanho), ("naturezaLegal", ModalidadeErrorCodes.NaturezaInvalida));
        resultado.Error!.Code.Should().Be(ModalidadeErrorCodes.DescricaoTamanho);
        _unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Legal fixa com regra malformada não decide pela guarda e devolve a recusa da regra")]
    public async Task Handle_LegalFixaComRegraMalformada_DevolveARecusaDaRegra()
    {
        Modalidade existente = ExistenteNoRepositorio("LB_PPI");
        var comando = new AtualizarModalidadeCommand(
            existente.Id, Nome: ModalidadesDeTeste.Nome, NaturezaLegal: "AMPLA", RegraDeAplicabilidade: [[]]);

        Result resultado = await Atualizar(comando);

        Recusas(resultado).Should().Equal(("regraDeAplicabilidade[0]", "ClausulaDnf.ClausulaVazia"));
    }
}
