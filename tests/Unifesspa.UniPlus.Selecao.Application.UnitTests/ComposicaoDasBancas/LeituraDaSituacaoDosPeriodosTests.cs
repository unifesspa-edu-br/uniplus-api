namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LeituraDaSituacaoDosPeriodosTests
{
    private static readonly DateTimeOffset Inicio = CenarioDaAgendaDeTeste.Inicio;
    private readonly CenarioDaAgendaDeTeste _cenario = new();

    [Fact]
    public async Task Ler_SemCadastro_NaoConsultaConfiguracao()
    {
        Result<SituacaoDosPeriodosDto?> resultado = await Ler(new(_cenario.Banca.BancaId, [], []), Guid.NewGuid());
        resultado.Value!.Situacao.Codigo.Should().Be("SEM_PERIODO_INFORMADO");
        resultado.Value.Situacao.Rotulo.Should().Be("Sem período informado");
        resultado.Value.PeriodosComFaltas.Should().BeEmpty();
        await _cenario.Processos.DidNotReceiveWithAnyArgs().ObterVersaoVigenteAsync(default, default, default);
    }

    [Fact]
    public async Task Ler_CadastroSemPeriodos_NaoConsultaConfiguracao()
    {
        Cadastrar([]);
        Result<SituacaoDosPeriodosDto?> resultado = await Ler(new(_cenario.Banca.BancaId, [], []), Guid.NewGuid());
        resultado.Value!.Situacao.Codigo.Should().Be("SEM_PERIODO_INFORMADO");
        resultado.Value.PeriodosComFaltas.Should().BeEmpty();
        await _cenario.Processos.DidNotReceiveWithAnyArgs().ObterVersaoVigenteAsync(default, default, default);
    }

    [Fact]
    public async Task Ler_ComposicaoCompleta_DevolveSituacaoCompleta()
    {
        Cadastrar([new(1, Inicio, Inicio.AddHours(2))]);
        Result<SituacaoDosPeriodosDto?> resultado = await LerNaFase(_cenario.ComposicaoCompleta());
        resultado.Value!.Situacao.Codigo.Should().Be("COMPLETA");
        resultado.Value.Situacao.Rotulo.Should().Be("Completa em todos os períodos");
        resultado.Value.PeriodosComFaltas.Should().BeEmpty();
    }

    [Fact]
    public async Task Ler_FaltaEmUmDeDoisPeriodos_DevolveApenasEssePeriodo()
    {
        Cadastrar([new(1, Inicio, Inicio.AddHours(2)), new(2, Inicio.AddDays(1), Inicio.AddDays(1).AddHours(2))]);
        ComposicaoDaBanca composicao = ComPresidencia(Inicio, Inicio.AddHours(2));
        SituacaoDosPeriodosDto situacao = (await LerNaFase(composicao)).Value!;
        situacao.Situacao.Codigo.Should().Be("COM_FALTAS");
        situacao.Situacao.Rotulo.Should().Be("Faltam pessoas em algum período");
        situacao.PeriodosComFaltas.Should().ContainSingle().Which.NumeroDaChamada.Should().Be(2);
    }

    [Fact]
    public async Task Ler_DuasFaltasNoPeriodo_DevolveOsDoisTrechos()
    {
        Cadastrar([new(1, Inicio, Inicio.AddHours(3))]);
        ComposicaoDaBanca presidencia = ComPresidencia(Inicio.AddHours(1), Inicio.AddHours(2));
        ComposicaoDaBanca composicao = new(_cenario.Banca.BancaId, [.. presidencia.Designacoes, Integrante(Inicio.AddHours(2))], []);
        SituacaoDosPeriodosDto situacao = (await LerNaFase(composicao)).Value!;
        PeriodoComFaltasDto periodo = situacao.PeriodosComFaltas.Should().ContainSingle().Which;
        periodo.Faltas.Select(t => (t.IniciaEm, t.TerminaEm, t.Titulares, t.Presidencia)).Should().Equal(
            (Inicio, Inicio.AddHours(1), 1, true), (Inicio.AddHours(2), Inicio.AddHours(3), 0, true));
    }

    [Fact]
    public async Task Ler_PeriodoSemChamada_DevolveNumeroNulo()
    {
        Cadastrar([new(null, Inicio, Inicio.AddHours(1))], organizadaEmChamadas: false);
        SituacaoDosPeriodosDto situacao = (await LerNaFase(new(_cenario.Banca.BancaId, [], []))).Value!;
        situacao.PeriodosComFaltas.Should().ContainSingle().Which.NumeroDaChamada.Should().BeNull();
    }

    [Fact]
    public async Task Ler_PeriodosForaDeOrdem_DevolveEmOrdemDeInicio()
    {
        Cadastrar([new(2, Inicio.AddDays(1), Inicio.AddDays(1).AddHours(1)), new(1, Inicio, Inicio.AddHours(1))]);
        SituacaoDosPeriodosDto situacao = (await LerNaFase(new(_cenario.Banca.BancaId, [], []))).Value!;
        situacao.PeriodosComFaltas.Select(p => p.IniciaEm).Should().Equal(Inicio, Inicio.AddDays(1));
    }

    [Fact]
    public async Task Ler_ComPeriodoEBancaForaDaVersao_DevolveSituacaoNula()
    {
        Cadastrar([new(1, Inicio, Inicio.AddHours(2))]);
        Result<SituacaoDosPeriodosDto?> resultado = await Ler(new(_cenario.Banca.BancaId, [], []), Guid.NewGuid());
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().BeNull();
    }

    private async Task<Result<SituacaoDosPeriodosDto?>> LerNaFase(ComposicaoDaBanca composicao)
    {
        Result<ConfiguracaoVigente> configuracao = await _cenario.Configuracoes().LerAsync(_cenario.Banca.ProcessoSeletivoId,
            CenarioDaAgendaDeTeste.Instante, default);
        Guid fase = BancasResolvidasDaConfiguracao.Das(configuracao.Value!.Configuracao).Buscar(_cenario.Banca.BancaId)!.FaseId;
        return await Ler(composicao, fase);
    }

    private Task<Result<SituacaoDosPeriodosDto?>> Ler(ComposicaoDaBanca composicao, Guid fase) =>
        new LeituraDaSituacaoDosPeriodos(_cenario.Cadastros, _cenario.Configuracoes(), TimeProvider.System).LerAsync(
            new(_cenario.Banca.ProcessoSeletivoId, fase, _cenario.Etapa.Id, _cenario.Banca.BancaId),
            composicao, CenarioDaAgendaDeTeste.Instante, default);

    private void Cadastrar(PeriodoDeTrabalhoInformado?[] periodos, bool organizadaEmChamadas = true)
    {
        IdentidadeDaBanca identidade = IdentidadeDaBanca.Criar(_cenario.Banca.BancaId, ChaveLocal.Criar("banca").Value!, LugarDaBanca.Etapa);
        ((IParteDoProcesso)identidade).VincularProcesso(_cenario.Banca.ProcessoSeletivoId);
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada(identidade);
        cadastro.Alterar(new DadosDoCadastroDaBanca("Banca", null, periodos) { FaseOrganizadaEmChamadas = organizadaEmChamadas },
            CenarioDaAgendaDeTeste.Presidencia, CenarioDaAgendaDeTeste.Instante).IsSuccess.Should().BeTrue();
        _cenario.Cadastros.ListarParaLeituraAsync(default, default!, default).ReturnsForAnyArgs(
            new Dictionary<Guid, CadastroNaRevisao> { [_cenario.Banca.BancaId] = new(cadastro, RevisaoDoRegistro.SemRegistro) });
    }

    private ComposicaoDaBanca ComPresidencia(DateTimeOffset inicio, DateTimeOffset fim)
    {
        PessoaDaBanca pessoa = CenarioDaAgendaDeTeste.Presidencia;
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(_cenario.Banca.BancaId, pessoa, TitularidadeNaBanca.Titular,
            FuncaoNaBanca.Presidencia, inicio, fim);
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), pessoa, CenarioDaAgendaDeTeste.Instante);
        return new(_cenario.Banca.BancaId, [designacao], []);
    }

    private DesignacaoNaBanca Integrante(DateTimeOffset inicio)
    {
        PessoaDaBanca pessoa = new("emissor", "integrante");
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(_cenario.Banca.BancaId, pessoa, TitularidadeNaBanca.Titular,
            FuncaoNaBanca.Integrante, inicio);
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), pessoa, CenarioDaAgendaDeTeste.Instante);
        return designacao;
    }
}
