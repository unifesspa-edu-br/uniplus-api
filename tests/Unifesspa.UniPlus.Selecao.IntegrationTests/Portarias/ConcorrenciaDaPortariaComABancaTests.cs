namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using System.Globalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;

/// <summary>A portaria e a composição da banca mudando ao mesmo tempo: quem chega depois espera e vê o que ficou gravado.</summary>
public sealed class ConcorrenciaDaPortariaComABancaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "A retirada espera a escolha para a banca e é recusada porque a pessoa está nela")]
    public async Task Retirar_DuranteAEscolha_EsperaERecusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca banca = await c.BancaDaEtapaAsync();
        PessoaDaPortaria pessoa = await c.IncluirNaPortariaAsync(new("emissor", "escolhida"), banca.BancaId);
        await using TransacaoQueRetemBloqueios escolha = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await EscolherAsync(escolha, c, banca, pessoa.Id)).IsSuccess.Should().BeTrue();
        await using TransacaoQueRetemBloqueios retirada = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);

        Task<(Result Resposta, IEnumerable<object> Mensagens)> espera = RetirarAsync(retirada, c, pessoa.Id);
        await AguardarBloqueioAsync(fixture.ConnectionString, retirada.Contexto, pidBloqueador: PidDoBackend(escolha.Contexto));
        await escolha.ConfirmarAsync();

        (await espera.WaitAsync(EsperaMaxima)).Resposta.Errors.Select(e => e.Error.Code)
            .Should().Equal(PortariaErrorCodes.PessoaEmBancaNaoEncerrada);
        (await ApoioDaPortariaConcorrente.LerAsync(c.Contexto, c.PortariaId)).Pessoas.Should().Contain(p => p.Id == pessoa.Id);
    }

    [Fact(DisplayName = "A escolha para a banca espera a retirada e não encontra mais a pessoa na portaria")]
    public async Task Escolher_DuranteARetirada_EsperaERecusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca banca = await c.BancaDaEtapaAsync();
        PessoaDaPortaria pessoa = await c.IncluirNaPortariaAsync(new("emissor", "retirada"), banca.BancaId);
        await using TransacaoQueRetemBloqueios retirada = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await RetirarAsync(retirada, c, pessoa.Id)).Resposta.IsSuccess.Should().BeTrue();
        await using TransacaoQueRetemBloqueios escolha = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);

        Task<Result<Guid>> espera = EscolherAsync(escolha, c, banca, pessoa.Id);
        await AguardarBloqueioAsync(fixture.ConnectionString, escolha.Contexto, pidBloqueador: PidDoBackend(retirada.Contexto));
        await retirada.ConfirmarAsync();

        (await espera.WaitAsync(EsperaMaxima)).Errors.Select(e => e.Error.Code).Should().Contain(PortariaErrorCodes.PessoaNaoEncontrada);
        (await c.DesignacoesDaBancaAsync(banca.BancaId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A mudança do número espera a primeira confirmação e é recusada")]
    public async Task MudarNumero_DuranteAPrimeiraConfirmacao_EsperaERecusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (VinculosDaBanca banca, Guid portariaId) = await ComPresidenciaEmMontagemNaPortariaNovaAsync(c);
        await using TransacaoQueRetemBloqueios confirmacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await ConfirmarAsync(confirmacao, c, banca, CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1))).IsSuccess.Should().BeTrue();
        await using TransacaoQueRetemBloqueios alteracao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);

        Task<Result<RevisaoDoRegistro>> espera = MudarNumeroAsync(alteracao, c, portariaId, "PORTARIA 9/2025");
        await AguardarBloqueioAsync(fixture.ConnectionString, alteracao.Contexto, pidBloqueador: PidDoBackend(confirmacao.Contexto));
        await confirmacao.ConfirmarAsync();

        (await espera.WaitAsync(EsperaMaxima)).Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.NumeroEDataNaoMudam);
        (await ApoioDaPortariaConcorrente.LerAsync(c.Contexto, portariaId)).Numero.Should().Be("PORTARIA 2/2025");
    }

    [Fact(DisplayName = "A primeira confirmação espera a mudança do número e vale para a portaria já com o número novo")]
    public async Task Confirmar_DuranteAMudancaDoNumero_EsperaEConfirma()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (VinculosDaBanca banca, Guid portariaId) = await ComPresidenciaEmMontagemNaPortariaNovaAsync(c);
        await using TransacaoQueRetemBloqueios alteracao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await MudarNumeroAsync(alteracao, c, portariaId, "PORTARIA 9/2025")).IsSuccess.Should().BeTrue();
        await using TransacaoQueRetemBloqueios confirmacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);

        Task<Result> espera = ConfirmarAsync(confirmacao, c, banca, CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1));
        await AguardarBloqueioAsync(fixture.ConnectionString, confirmacao.Contexto, pidBloqueador: PidDoBackend(alteracao.Contexto));
        await alteracao.ConfirmarAsync();

        (await espera.WaitAsync(EsperaMaxima)).IsSuccess.Should().BeTrue();
        await confirmacao.ConfirmarAsync();
        (await ApoioDaPortariaConcorrente.LerAsync(c.Contexto, portariaId)).Numero.Should().Be("PORTARIA 9/2025");
    }

    [Fact(DisplayName = "Dois cadastros ao mesmo tempo com o mesmo número: o segundo recebe a recusa de número repetido")]
    public async Task Cadastrar_MesmoNumeroAoMesmoTempo_SegundoRecebeNumeroRepetido()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca banca = await c.BancaDaEtapaAsync();
        DadosDaPortaria dados = new("PORTARIA 4/2026", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1), [banca.BancaId]);
        CadastrarPortariaCommand comando = new(c.ProcessoId, dados);
        await using TransacaoQueRetemBloqueios primeiro = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await ApoioDaPortariaConcorrente.Cadastro(primeiro).Handle(comando, default)).IsSuccess.Should().BeTrue();
        await using TransacaoQueRetemBloqueios segundo = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);

        Task<Result<PortariaCadastradaDto>> espera = ApoioDaPortariaConcorrente.Cadastro(segundo).Handle(comando, default);
        await AguardarBloqueioAsync(fixture.ConnectionString, segundo.Contexto, pidBloqueador: PidDoBackend(primeiro.Contexto));
        await primeiro.ConfirmarAsync();

        (await espera.WaitAsync(EsperaMaxima)).Errors.Select(e => e.Error.Code).Should().Equal(PortariaErrorCodes.NumeroRepetido);
    }

    private static Task<Result<Guid>> EscolherAsync(
        TransacaoQueRetemBloqueios t, CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca, Guid pessoaId) =>
        MontarIntegrantes(t, banca).Handle(
            new IncluirIntegranteNaComposicaoCommand(c.ProcessoId, banca.FaseId, banca.EtapaId, banca.BancaId, pessoaId,
                TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia, CenarioDeDesignacaoParaAutorizacao.Inicio, null), default);

    private static Task<(Result Resposta, IEnumerable<object> Mensagens)> RetirarAsync(
        TransacaoQueRetemBloqueios t, CenarioDeDesignacaoParaAutorizacao c, Guid pessoaId) =>
        ApoioDaPortariaConcorrente.Retirada(t).Handle(new(c.ProcessoId, c.PortariaId, pessoaId), default);

    // A portaria nova ainda não fundamentou designação confirmada: o número dela pode mudar até a primeira.
    private static async Task<(VinculosDaBanca Banca, Guid PortariaId)> ComPresidenciaEmMontagemNaPortariaNovaAsync(
        CenarioDeDesignacaoParaAutorizacao c)
    {
        VinculosDaBanca banca = await c.BancaDaEtapaAsync();
        Guid portariaId = (await PortariasNoBancoDeTeste.CadastrarAsync(c.Contexto, c.ProcessoId, "PORTARIA 2/2025", banca.BancaId)).Id;
        PessoaDaBanca pessoa = new("emissor", "presidencia-nova");
        await PortariasNoBancoDeTeste.IncluirAsync(c.Contexto, portariaId, pessoa);
        DesignacaoNaBanca linha = DesignacaoNaBanca.Criar(banca.BancaId, pessoa, TitularidadeNaBanca.Titular,
            FuncaoNaBanca.Presidencia, CenarioDeDesignacaoParaAutorizacao.Inicio, null);
        linha.EscolhidaNaPortaria(portariaId);
        c.Contexto.Add(linha);
        await c.Contexto.SaveChangesAsync();
        return (banca, portariaId);
    }

    private static async Task<Result<RevisaoDoRegistro>> MudarNumeroAsync(
        TransacaoQueRetemBloqueios t, CenarioDeDesignacaoParaAutorizacao c, Guid portariaId, string numero)
    {
        PortariaDeDesignacao atual = await ApoioDaPortariaConcorrente.LerAsync(t.Contexto, portariaId);
        uint versao = (await ApoioDaPortariaConcorrente.Portarias(t.Contexto).ObterVersaoAsync(c.ProcessoId, portariaId, default))!.Value;
        PrecondicaoIfMatch lida = IfMatchHeader.Analisar(string.Create(CultureInfo.InvariantCulture, $"\"{versao}\"")).Value!;
        DadosDaPortaria dados = new(numero, atual.Data, [.. atual.Analises.Select(a => a.AnaliseId)]);
        return await ApoioDaPortariaConcorrente.Alteracao(t).Handle(new(c.ProcessoId, portariaId, dados, lida), default);
    }
}
