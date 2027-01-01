namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A consulta de quem pode assinar uma fase do rascunho: registra quem consultou antes de ler o cadastro, sem
/// gravar nada das pessoas da lista; a recusa e a falha do registro impedem as leituras.
/// </summary>
public sealed class AssinantesElegiveisDoRascunhoQueryHandlerTests
{
    private readonly CenarioDoRascunho _cenario = new();

    public AssinantesElegiveisDoRascunhoQueryHandlerTests() =>
        _cenario.Verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(
            DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Permitido, PermissaoSelecao.ProcessosConfigurar.Requisito));

    [Fact]
    public void ToString_AssinanteElegivel_NaoExibeCodigoNemNome()
    {
        AssinanteElegivelDto pessoa = new("conta-ficticia-a", "Pessoa fictícia", new("Unidade fictícia", "UF"));
        pessoa.ToString().Should().NotContain(pessoa.Codigo).And.NotContain(pessoa.Nome);
    }

    [Theory]
    [InlineData("{\"chave\":\"fase\"}", "ProcessoSeletivo.FaseSemUnidadeResponsavel")]
    [InlineData("{\"chave\":\"fase\",\"unidadeResponsavelCodigo\":\"DESCONHECIDA\"}", "FaseCronograma.UnidadeResponsavelNaoEncontrada")]
    public async Task Handle_UnidadeAusenteOuDesconhecida_DevolveErroCorrespondente(string fase, string codigoEsperado)
    {
        RascunhoDeProcessoSeletivo rascunho = CriarRascunho(fase);
        Result<IReadOnlyList<AssinanteElegivelDto>> resultado = await Consultar(rascunho.Id);
        resultado.Error!.Code.Should().Be(codigoEsperado);
        await _cenario.Assinantes.DidNotReceiveWithAnyArgs().ListarAptosDasUnidadesAsync(default!, default);
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default!, default!);
    }

    [Fact]
    public async Task Handle_FaseInexistente_DevolveNaoEncontrada()
    {
        RascunhoDeProcessoSeletivo rascunho = CriarRascunho("{\"chave\":\"outra\"}");
        (await Consultar(rascunho.Id)).Error!.Code.Should().Be("MotivoDeDecisao.FaseOuEtapaNaoEncontrada");
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default!, default!);
    }

    [Fact]
    public async Task Handle_PessoaNaUnidadeDaFase_DevolveDadosDaOferta()
    {
        RascunhoDeProcessoSeletivo rascunho = CriarRascunho("{\"chave\":\"fase\",\"unidadeResponsavelCodigo\":\"CEPS\"}");
        ComPessoaNaUnidadeDaFase();
        Result<IReadOnlyList<AssinanteElegivelDto>> resultado = await Consultar(rascunho.Id);
        resultado.Value.Should().ContainSingle().Which.Unidade.Sigla.Should().Be(CenarioDoRascunho.Ceps.Sigla);
    }

    [Fact(DisplayName = "A consulta registra quem consultou antes de ler o cadastro, e o registro cita o processo uma vez")]
    public async Task Handle_ConsultaPermitida_RegistraAntesDeLerOCadastro()
    {
        RascunhoDeProcessoSeletivo rascunho = CriarRascunho("{\"chave\":\"fase\",\"unidadeResponsavelCodigo\":\"CEPS\"}");
        ComPessoaNaUnidadeDaFase();
        await Consultar(rascunho.Id);
        await _cenario.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.ProcessoSeletivo,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Single() == rascunho.Id),
            Arg.Any<bool>(), Arg.Any<CancellationToken>());
        Received.InOrder(() =>
        {
            _ = _cenario.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
            _ = _cenario.Assinantes.Received(1).ListarAptosDasUnidadesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "A lista vazia também gera o registro")]
    public async Task Handle_ListaVazia_GeraRegistro()
    {
        RascunhoDeProcessoSeletivo rascunho = CriarRascunho("{\"chave\":\"fase\",\"unidadeResponsavelCodigo\":\"CEPS\"}");
        _cenario.Assinantes.ListarAptosDasUnidadesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
        _cenario.Unidades.ObterPorIdSemCacheAsync(CenarioDoRascunho.Ceps.Id, Arg.Any<CancellationToken>()).Returns(CenarioDoRascunho.Ceps);
        Result<IReadOnlyList<AssinanteElegivelDto>> resultado = await Consultar(rascunho.Id);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().BeEmpty();
        await _cenario.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.ProcessoSeletivo,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Single() == rascunho.Id),
            Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Repetir a consulta gera um registro novo")]
    public async Task Handle_ConsultaRepetida_GeraRegistroNovo()
    {
        RascunhoDeProcessoSeletivo rascunho = CriarRascunho("{\"chave\":\"fase\",\"unidadeResponsavelCodigo\":\"CEPS\"}");
        _cenario.Assinantes.ListarAptosDasUnidadesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
        _cenario.Unidades.ObterPorIdSemCacheAsync(CenarioDoRascunho.Ceps.Id, Arg.Any<CancellationToken>()).Returns(CenarioDoRascunho.Ceps);
        await Consultar(rascunho.Id);
        await Consultar(rascunho.Id);
        await _cenario.Verificador.Received(2).RegistrarParaCadaAsync(
            Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.ProcessoSeletivo,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Single() == rascunho.Id),
            Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Quando o registro não é gravado, a exceção sobe e nem o cadastro nem as unidades da lista são lidos")]
    public async Task Handle_FalhaNoRegistro_ExcecaoSobeESemLeituras()
    {
        RascunhoDeProcessoSeletivo rascunho = CriarRascunho("{\"chave\":\"fase\",\"unidadeResponsavelCodigo\":\"CEPS\"}");
        ComPessoaNaUnidadeDaFase();
        _cenario.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default!, default!).ReturnsForAnyArgs(
            Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("registro fora do ar"))));
        Func<Task> consultar = () => Consultar(rascunho.Id);
        await consultar.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        await _cenario.Assinantes.DidNotReceiveWithAnyArgs().ListarAptosDasUnidadesAsync(default!, default);
    }

    [Fact(DisplayName = "Sem permissão, a recusa é a de hoje e nem o registro nem o cadastro saem lidos")]
    public async Task Handle_SemPermissao_RecusaAtualSemLeitura()
    {
        RascunhoDeProcessoSeletivo rascunho = CriarRascunho("{\"chave\":\"fase\",\"unidadeResponsavelCodigo\":\"CEPS\"}");
        _cenario.NaoPodeConfigurarEm(CenarioDoRascunho.Ceps);
        Result<IReadOnlyList<AssinanteElegivelDto>> resultado = await Consultar(rascunho.Id);
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default!, default!);
        await _cenario.Assinantes.DidNotReceiveWithAnyArgs().ListarAptosDasUnidadesAsync(default!, default);
    }

    [Fact(DisplayName = "Com a permissão retirada na consulta, a recusa é a de hoje e o cadastro não é lido")]
    public async Task Handle_PermissaoRetiradaNaConsulta_RecusaSemLeitura()
    {
        RascunhoDeProcessoSeletivo rascunho = CriarRascunho("{\"chave\":\"fase\",\"unidadeResponsavelCodigo\":\"CEPS\"}");
        _cenario.Verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(
            DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Negado, PermissaoSelecao.ProcessosConfigurar.Requisito));
        Result<IReadOnlyList<AssinanteElegivelDto>> resultado = await Consultar(rascunho.Id);
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        await _cenario.Assinantes.DidNotReceiveWithAnyArgs().ListarAptosDasUnidadesAsync(default!, default);
    }

    [Fact(DisplayName = "A hierarquia com ciclo devolve a recusa de hoje, sem registrar leitura nem ler as pessoas")]
    public async Task Handle_HierarquiaComCiclo_RecusaSemRegistroSemPessoas()
    {
        RascunhoDeProcessoSeletivo rascunho = CriarRascunho("{\"chave\":\"fase\",\"unidadeResponsavelCodigo\":\"CEPS\"}");
        ComHierarquiaComCiclo();
        Result<IReadOnlyList<AssinanteElegivelDto>> resultado = await Consultar(rascunho.Id);
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("Assinantes.HierarquiaComCiclo");
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default!, default!);
        await _cenario.Assinantes.DidNotReceiveWithAnyArgs().ListarAptosDasUnidadesAsync(default!, default);
    }

    private RascunhoDeProcessoSeletivo CriarRascunho(string fase) =>
        _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, "{\"cronograma\":{\"fases\":[" + fase + "]}}");

    private void ComPessoaNaUnidadeDaFase()
    {
        _cenario.Unidades.ObterPorIdSemCacheAsync(CenarioDoRascunho.Ceps.Id, Arg.Any<CancellationToken>()).Returns(CenarioDoRascunho.Ceps);
        _cenario.Assinantes.ListarAptosDasUnidadesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new AssinanteView("conta-ficticia-a", "Pessoa fictícia", CenarioDoRascunho.Ceps.Id, true, true)]);
    }

    private void ComHierarquiaComCiclo()
    {
        _cenario.Unidades.ObterPorIdSemCacheAsync(CenarioDoRascunho.Ceps.Id, Arg.Any<CancellationToken>())
            .Returns(CenarioDoRascunho.Ceps with { UnidadeSuperiorId = CenarioDoRascunho.Cga.Id });
        _cenario.Unidades.ObterPorIdSemCacheAsync(CenarioDoRascunho.Cga.Id, Arg.Any<CancellationToken>())
            .Returns(CenarioDoRascunho.Cga with { UnidadeSuperiorId = CenarioDoRascunho.Ceps.Id });
    }

    private Task<Result<IReadOnlyList<AssinanteElegivelDto>>> Consultar(Guid id) =>
        AssinantesElegiveisDoRascunhoQueryHandler.Handle(new(id, "fase"), Servico(), CancellationToken.None);

    private ConsultaDosAssinantesElegiveisDoRascunho Servico() =>
        new(_cenario.Rascunhos, _cenario.Verificador, _cenario.Unidades, _cenario.Assinantes,
            new LeituraDosAssinantesDaConfiguracao(_cenario.Assinantes, _cenario.Unidades),
            new RegistroDaLeituraDosAssinantes(_cenario.Verificador));
}
