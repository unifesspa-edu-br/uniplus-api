namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

/// <summary>A unidade que cuida das bancas é resolvida no cadastro a cada gravação das etapas; o campo ausente retira a declaração.</summary>
public sealed class DefinirEtapasUnidadeDasBancasTests
{
    private readonly IResolvedorDaUnidadeResponsavel _unidades = ResolvedorDeUnidadeDeTeste.ComAsUnidadesDeTeste();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    [Fact]
    public async Task Handle_UnidadeDoCadastro_GravaACopiaNaEtapa()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await DefinirAsync(processo, Entrada("Prova", 1) with { UnidadeDasBancasId = UnidadesDeTeste.Cga.OrigemId });

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.Etapas.Single().UnidadeDasBancas.Should().Be(UnidadesDeTeste.Cga);
    }

    [Fact]
    public async Task Handle_CampoOmitido_RetiraADeclaracaoSemConsultarOCadastro()
    {
        EtapaProcesso etapa = EtapaDeProvaObjetiva("Prova");
        etapa.DefinirUnidadeDasBancas(UnidadesDeTeste.Cga);
        ProcessoSeletivo processo = ProcessoComAEtapa(etapa);

        Result resultado = await DefinirAsync(processo, Entrada("Prova", 1, etapa.Id));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.Etapas.Single().Id.Should().Be(etapa.Id);
        processo.Etapas.Single().UnidadeDasBancas.Should().BeNull();
        await _unidades.DidNotReceiveWithAnyArgs().ResolverAsync(default, default);
    }

    [Fact]
    public async Task Handle_UnidadesInexistentesEmDuasEtapas_RecusaAsDuasSemGravar()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        Guid ausente = Guid.CreateVersion7();

        Result resultado = await DefinirAsync(processo,
            Entrada("Prova", 1) with { UnidadeDasBancasId = ausente }, Entrada("Outra prova", 2) with { UnidadeDasBancasId = ausente });

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("etapas[0].unidadeDasBancasId", EtapaProcessoErrorCodes.UnidadeDasBancasNaoEncontrada),
            ("etapas[1].unidadeDasBancasId", EtapaProcessoErrorCodes.UnidadeDasBancasNaoEncontrada));
        resultado.Error!.Message.Should().Contain("'Prova'").And.NotContain(ausente.ToString());
        processo.Etapas.Should().BeEmpty();
        await _unidades.Received(1).ResolverAsync(ausente, Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private Task<Result> DefinirAsync(ProcessoSeletivo processo, params EtapaProcessoInput[] etapas) => Executar(
        new DefinirEtapasCommand(processo.Id, etapas), RepositorioCom(processo), _unitOfWork, cadastros: new CadastrosDeApoioDeDefinirEtapas { Unidades = _unidades });

    private static EtapaProcessoInput Entrada(string nome, int ordem, Guid? id = null) =>
        EtapaInput(nome, CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 1m, null, ordem, id);
}
