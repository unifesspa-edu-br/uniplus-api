namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Predicados;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A ordem das recusas do pedido, das referências e da modalidade procurada.
/// </summary>
public sealed class AtualizarModalidadeOrdemDasRecusasTests
{
    private const string NomeDeOutraModalidade = "Nome de outra modalidade";

    private static readonly IReadOnlyList<IReadOnlyList<CondicaoDoPredicadoInput>> Incondicional = [];

    private readonly IModalidadeRepository _repository = Substitute.For<IModalidadeRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IDadoCandidatoRepository _dadoRepository = Substitute.For<IDadoCandidatoRepository>();
    private readonly IPrecedenciaFaseRepository _precedenciaRepository = Substitute.For<IPrecedenciaFaseRepository>();

    private Task<Result> Atualizar(AtualizarModalidadeCommand comando) =>
        AtualizarModalidadeCommandHandler.Handle(
            comando, _repository, _dadoRepository, _precedenciaRepository, _unitOfWork, CancellationToken.None);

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

    [Fact(DisplayName = "Modalidade inexistente soma recusas do pedido, referências e aviso")]
    public async Task Handle_IdInexistenteComCorpoInvalido_SomaTodasAsRecusas()
    {
        Guid id = Guid.CreateVersion7();
        _repository.CodigosVivosExistemAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(false);

        Result resultado = await Atualizar(ComandoComTodasAsRecusas(id));

        Recusas(resultado).Should().Equal(
            ("descricao", ModalidadeErrorCodes.DescricaoTamanho),
            ("regraDeAplicabilidade[0]", "ClausulaDnf.ClausulaVazia"),
            ("remanejamento.regra", ModalidadeErrorCodes.NaturezaRemanejamentoIncoerente),
            ("composicaoOrigem", ModalidadeErrorCodes.ReferenciaInexistenteOuInativa),
            ("remanejamento.destino", ModalidadeErrorCodes.ReferenciaInexistenteOuInativa),
            (null, ModalidadeErrorCodes.NaoEncontrada));
        await _repository.DidNotReceive().NomeExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _dadoRepository.DidNotReceive().ListarTodosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SemModalidade_ConfereCatalogoESomaAvisoPorUltimo()
    {
        CatalogoComDadoDesativado("POSTERIOR", "RESULTADO_FINAL");
        _repository.CodigosVivosExistemAsync(Arg.Is<IReadOnlyCollection<string>>(c => c.Count == 1 && c.Contains("AC")), Arg.Any<CancellationToken>()).Returns(true);
        var comando = new AtualizarModalidadeCommand(Guid.CreateVersion7(), Nome: "", NaturezaLegal: "ACAO_AFIRMATIVA",
            ComposicaoVagas: "RETIRADA_DE_OUTRA_MODALIDADE", ComposicaoOrigem: "XPTO",
            Remanejamento: new("DESTINO_UNICO", Destino: "AC"), RegraDeAplicabilidade: [[Condicao("POSTERIOR")]]);

        Result resultado = await Atualizar(comando);

        Recusas(resultado).Should().Equal(
            ("nome", ModalidadeErrorCodes.NomeObrigatorio),
            ("composicaoOrigem", ModalidadeErrorCodes.ReferenciaInexistenteOuInativa),
            ("regraDeAplicabilidade[0][0].dado", ModalidadeErrorCodes.RegraCitaDadoPosteriorAInscricao),
            (null, ModalidadeErrorCodes.NaoEncontrada));
        await _repository.DidNotReceive().NomeExisteEntreVivosAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ModalidadeExistente_ConfereCadaRecusaUmaVezNaOrdem()
    {
        Modalidade existente = ExistenteNoRepositorio("LB_PPI");
        CatalogoComDadoDesativado("INATIVO", "INSCRICAO");
        ConfigurarNomeRepetido(existente.Id);
        Result resultado = await Atualizar(ComandoComAutorreferencia(existente.Id));

        Recusas(resultado).Should().Equal(
            ("remanejamento.regra", ModalidadeErrorCodes.NaturezaRemanejamentoIncoerente),
            ("regraDeAplicabilidade", ModalidadeErrorCodes.AmplaConcorrenciaComCondicao),
            ("composicaoOrigem", ModalidadeErrorCodes.ComposicaoOrigemCircular),
            ("remanejamento.destino", ModalidadeErrorCodes.ReferenciaInexistenteOuInativa),
            ("regraDeAplicabilidade[0][0].dado", ModalidadeErrorCodes.RegraCitaDadoDesativado),
            (null, ModalidadeErrorCodes.EstruturaProtegidaNaoEditavel),
            ("nome", ModalidadeErrorCodes.NomeJaExiste));
    }

    private void ConfigurarNomeRepetido(Guid id) =>
        _repository.NomeExisteEntreVivosAsync(NomeDeOutraModalidade, id, Arg.Any<CancellationToken>()).Returns(true);

    private static AtualizarModalidadeCommand ComandoComAutorreferencia(Guid id) => new(
        id, Nome: NomeDeOutraModalidade, NaturezaLegal: "AMPLA",
        ComposicaoVagas: "RETIRADA_DE_OUTRA_MODALIDADE", ComposicaoOrigem: "LB_PPI",
        Remanejamento: new("DESTINO_UNICO", Destino: "XPTO"), RegraDeAplicabilidade: [[Condicao("INATIVO")]]);

    private void CatalogoComDadoDesativado(string codigo, string ponto)
    {
        DadoCandidato dado = Dado(codigo, ponto);
        dado.Desativar();
        _dadoRepository.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([dado]);
    }

    private static CondicaoDoPredicadoInput Condicao(string dado) => new(dado, "IGUAL", JsonSerializer.SerializeToElement(true));

    private static DadoCandidato Dado(string codigo, string ponto) => CriacaoDoDado.CriarDoAdministrador(
        new DescritivoDoDado(codigo, codigo, "Descrição do dado."),
        new DefinicaoDoDado(TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, ponto,
            EscopoDado.Candidato, ClassificacaoDeProtecao.Sensivel, "Finalidade.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;

    [Fact(DisplayName = "Legal fixa soma a recusa do nome e a guarda da estrutura")]
    public async Task Handle_LegalFixaComEstruturaAlteradaENomeRecusado_SomaAsRecusas()
    {
        Modalidade existente = ExistenteNoRepositorio("LB_PPI");
        var comando = new AtualizarModalidadeCommand(
            existente.Id, Nome: new string('a', 201), NaturezaLegal: "ACAO_AFIRMATIVA", RegraDeAplicabilidade: Incondicional);

        Result resultado = await Atualizar(comando);

        Recusas(resultado).Should().Equal(
            ("nome", ModalidadeErrorCodes.NomeTamanho),
            ("remanejamento.regra", ModalidadeErrorCodes.NaturezaRemanejamentoIncoerente),
            ("regraDeAplicabilidade", ModalidadeErrorCodes.AcaoAfirmativaComOpcaoPelasCotasDaLei),
            (null, ModalidadeErrorCodes.EstruturaProtegidaNaoEditavel));
        resultado.Error!.Code.Should().Be(ModalidadeErrorCodes.NomeTamanho);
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
        _unitOfWork.DidNotReceive().DescartarAlteracoesNaoSalvas();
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
        _unitOfWork.DidNotReceive().DescartarAlteracoesNaoSalvas();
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
