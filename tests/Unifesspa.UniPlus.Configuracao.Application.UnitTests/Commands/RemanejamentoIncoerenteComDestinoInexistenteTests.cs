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
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A recusa da regra de remanejamento pela natureza da modalidade não esconde o destino inexistente: a existência do código
/// citado depende só do próprio código, e não da regra, e as duas recusas saem juntas, cada uma no seu campo.
/// </summary>
public sealed class RemanejamentoIncoerenteComDestinoInexistenteTests
{
    private const string CodigoInstitucional = "PSVR_COTA";
    private const string DestinoInexistente = "XPTO";

    private static readonly IReadOnlyList<IReadOnlyList<CondicaoDoPredicadoInput>> OptouPelasCotas =
        [[new CondicaoDoPredicadoInput(OpcaoPelasCotasDaLei.Fato, "IGUAL", JsonSerializer.SerializeToElement(true))]];
    private static readonly RemanejamentoDasVagasInformado DestinoUnicoInexistente = new("DESTINO_UNICO", Destino: DestinoInexistente);

    private static readonly (string? Campo, string Codigo)[] RecusasEsperadas =
    [
        ("remanejamento.regra", ModalidadeErrorCodes.NaturezaRemanejamentoIncoerente),
        ("remanejamento.destino", ModalidadeErrorCodes.ReferenciaInexistenteOuInativa),
    ];

    private readonly IModalidadeRepository _repository = Substitute.For<IModalidadeRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IFatoCandidatoRepository _fatoRepository = Substitute.For<IFatoCandidatoRepository>();
    private readonly IPrecedenciaFaseRepository _precedenciaRepository = Substitute.For<IPrecedenciaFaseRepository>();

    public RemanejamentoIncoerenteComDestinoInexistenteTests()
    {
        _repository.CodigosVivosExistemAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(false);
        _precedenciaRepository.ListarVivasAsync(Arg.Any<CancellationToken>()).Returns([]);
        _fatoRepository.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([FatoDaOpcaoPelasCotas()]);
    }

    [Fact(DisplayName = "Cadastrar cota reservada com destino único inexistente recusa a regra pela natureza e o destino inexistente")]
    public async Task Criar_CotaReservadaComDestinoUnicoInexistente_RecusaARegraEODestino()
    {
        var comando = new CriarModalidadeCommand(
            CodigoInstitucional, Nome: ModalidadesDeTeste.Nome, NaturezaLegal: "COTA_RESERVADA", ComposicaoVagas: "DENTRO_DA_RESERVA_LEGAL",
            Remanejamento: DestinoUnicoInexistente, RegraDeAplicabilidade: OptouPelasCotas);

        Result<Guid> resultado = await CriarModalidadeCommandHandler.Handle(
            comando, _repository, _fatoRepository, _precedenciaRepository, _unitOfWork, CancellationToken.None);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(RecusasEsperadas);
        await _repository.DidNotReceive().AdicionarAsync(Arg.Any<Modalidade>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Atualizar para cota reservada com destino único inexistente recusa a regra pela natureza e o destino inexistente")]
    public async Task Atualizar_CotaReservadaComDestinoUnicoInexistente_RecusaARegraEODestino()
    {
        Modalidade existente = ExistenteNoRepositorio();
        var comando = new AtualizarModalidadeCommand(
            existente.Id, Nome: ModalidadesDeTeste.Nome, NaturezaLegal: "COTA_RESERVADA", ComposicaoVagas: "DENTRO_DA_RESERVA_LEGAL",
            Remanejamento: DestinoUnicoInexistente, RegraDeAplicabilidade: OptouPelasCotas);

        Result resultado = await AtualizarModalidadeCommandHandler.Handle(
            comando, _repository, _fatoRepository, _precedenciaRepository, _unitOfWork, CancellationToken.None);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(RecusasEsperadas);
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private Modalidade ExistenteNoRepositorio()
    {
        Modalidade existente = Modalidade.Criar(CodigoInstitucional, new DeclaracaoDaModalidade(
                ModalidadesDeTeste.Nome, "Ampla", "AMPLA", "RESTANTE_DAS_VAGAS_OFERTADAS", null, null, null, null, null,
                PredicadoDnf.CriarDeCondicoesAgrupadas([]).Value!, null, null))
            .Value!;
        _repository.ObterPorIdAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);

        return existente;
    }

    private static FatoCandidato FatoDaOpcaoPelasCotas() =>
        CriacaoDoFato.CriarDoAdministrador(
            new DescritivoDoFato(OpcaoPelasCotasDaLei.Fato, OpcaoPelasCotasDaLei.Fato, "Descrição do fato."),
            new DefinicaoDoFato(
                TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, "INSCRICAO", EscopoFato.Candidato, ClassificacaoDeProtecao.Sensivel,
                "Enquadramento na reserva de vagas.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
}
