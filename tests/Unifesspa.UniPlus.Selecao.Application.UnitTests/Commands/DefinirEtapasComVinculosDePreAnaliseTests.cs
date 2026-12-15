namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

public sealed class DefinirEtapasComVinculosDePreAnaliseTests
{
    private static EtapaProcessoInput Etapa(
        string? fase = null, string? etapa = null, string? preAnalise = null, string? nome = "Prova Objetiva", Guid? id = null) =>
        EtapaInput(nome!, CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 1m, null, 1, id)
            with
        { FaseProdutoraChave = fase, EtapaProdutoraChave = etapa, EtapaDePreAnaliseChave = preAnalise };

    [Fact]
    public async Task Handle_EtapaComAsTresChaves_GravaEProjetaNaIdentificacao()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await ExecutarSobre(processo, null, Etapa(preAnalise: "conferir"));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.Etapas.Single().EtapaDePreAnaliseChave.Should().Be("conferir");
        IdentificacaoDaEtapaDto identificacao = ApoioDaProjecaoDasBancas.ProjetarEtapa(processo.Etapas.Single()).Identificacao;
        identificacao.EtapaDePreAnaliseChave.Should().Be("conferir");
        identificacao.FaseProdutoraChave.Should().BeNull();
        identificacao.EtapaProdutoraChave.Should().BeNull();
    }

    [Fact]
    public async Task Handle_FaseProdutoraOuEtapaProdutora_GravaCadaUmaNoSeuCampo()
    {
        ProcessoSeletivo comFase = ProcessoSemEtapas();
        ProcessoSeletivo comEtapa = ProcessoSemEtapas();

        (await ExecutarSobre(comFase, null, Etapa(fase: "fase_habilitacao"))).IsSuccess.Should().BeTrue();
        (await ExecutarSobre(comEtapa, null, Etapa(etapa: "producao"))).IsSuccess.Should().BeTrue();

        comFase.Etapas.Single().Vinculos.Should().Be(new VinculosDaPreAnalise("fase_habilitacao", null, null));
        comEtapa.Etapas.Single().Vinculos.Should().Be(new VinculosDaPreAnalise(null, "producao", null));
    }

    [Fact]
    public async Task Handle_RegravarSemAsChaves_RetiraOsVinculosDaMesmaEtapa()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        await ExecutarSobre(processo, null, Etapa(preAnalise: "conferir"));
        Guid id = processo.Etapas.Single().Id;

        Result resultado = await ExecutarSobre(processo, null, Etapa(id: id));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.Etapas.Single().Id.Should().Be(id);
        processo.Etapas.Single().Vinculos.Should().Be(VinculosDaPreAnalise.Nenhum);
    }

    [Fact]
    public async Task Handle_FaseProdutoraEEtapaProdutoraJuntas_RecusaSemGravar()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();

        Result resultado = await Executar(
            new DefinirEtapasCommand(processo.Id, [Etapa(fase: "fase_habilitacao", etapa: "producao")]), RepositorioCom(processo), unitOfWork);

        FieldError recusa = resultado.Errors.Should().ContainSingle().Which;
        recusa.Field.Should().Be("etapas[0].etapaProdutoraChave");
        recusa.Error.Code.Should().Be(EtapaProcessoErrorCodes.ProdutorasDeDadosSimultaneas);
        processo.Etapas.Should().BeEmpty();
        await unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ChaveForaDoFormatoDeChaveLocal_RecusaNoCampoDaChave()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();

        Result resultado = await ExecutarSobre(processo, null, Etapa(fase: "Fase Com Espaço", preAnalise: "OUTRA"));

        resultado.Errors.Select(static e => e.Field).Should().Equal("etapas[0].faseProdutoraChave", "etapas[0].etapaDePreAnaliseChave");
        resultado.Errors.Select(static e => e.Error.Code).Should().OnlyContain(codigo => codigo == ChaveLocal.CodigoDeErro);
    }

    [Fact]
    public async Task Handle_DuasEtapasComRecusasDiferentes_AcumulaNaOrdemDoPedido()
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        EtapaProcessoInput primeira = Etapa(fase: "a", etapa: "b");
        EtapaProcessoInput segunda = EtapaInput("Redação", CaraterEtapa.Classificatoria, TipoRedacaoOrigemId, 1m, null, 2) with { FaseProdutoraChave = "Errada" };

        Result resultado = await ExecutarSobre(processo, null, primeira, segunda);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("etapas[0].etapaProdutoraChave", EtapaProcessoErrorCodes.ProdutorasDeDadosSimultaneas),
            ("etapas[1].faseProdutoraChave", ChaveLocal.CodigoDeErro));
    }

    [Fact]
    public void Projetar_EtapaSemVinculos_NaoTrazNenhumaChaveNaIdentificacao()
    {
        EtapaProcesso etapa = EtapaDeProvaObjetiva("Prova");

        IdentificacaoDaEtapaDto identificacao = ApoioDaProjecaoDasBancas.ProjetarEtapa(etapa).Identificacao;

        (identificacao.FaseProdutoraChave, identificacao.EtapaProdutoraChave, identificacao.EtapaDePreAnaliseChave).Should().Be((null, null, null));
    }
}
