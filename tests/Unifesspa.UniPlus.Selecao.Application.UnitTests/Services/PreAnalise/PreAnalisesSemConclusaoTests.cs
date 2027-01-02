namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDoAvisoDaPreAnalise;

/// <summary>Quais cadastros contam no aviso e com que fim de prazo (UNI-REQ-0625).</summary>
public sealed class PreAnalisesSemConclusaoTests
{
    private static readonly DateTimeOffset Agora = Fim.AddHours(-47);

    private readonly CenarioDoAvisoDaPreAnalise _cenario = new();

    [Fact(DisplayName = "Os cadastros que impedem o envio contam, com o nome da banca, o fim do prazo e quem está com eles")]
    public async Task Listar_CadastrosQueImpedem_ContaPorFim()
    {
        DesignacaoNaBanca maria = _cenario.Avaliadora("maria");
        DesignacaoNaBanca joao = _cenario.Avaliadora("joao");
        _cenario.NovoCadastro(maria);
        _cenario.NovoCadastro(maria);
        _cenario.NovoCadastro(joao);

        IReadOnlyList<PreAnaliseSemConclusao> linhas = await ListarAsync();

        PreAnaliseSemConclusao linha = linhas.Should().ContainSingle().Which;
        (linha.CitacaoDaBanca, linha.Fim, linha.Quantidade).Should().Be(("Banca de pré-análise documental 1", Fim, 3));
        linha.DesignacoesComCadastro.Should().BeEquivalentTo([maria.Id, joao.Id]);
    }

    [Fact(DisplayName = "O cadastro de inscrição cancelada não conta, nem quem só tem ele entra entre os responsáveis")]
    public async Task Listar_InscricaoCancelada_NaoConta()
    {
        DesignacaoNaBanca maria = _cenario.Avaliadora("maria");
        _cenario.NovoCadastro(maria);
        _cenario.InscricoesCanceladas.Add(_cenario.NovoCadastro(_cenario.Avaliadora("joao")).InscricaoId);

        (await ListarAsync()).Should().BeEquivalentTo(
            [new PreAnaliseSemConclusao("Banca de pré-análise documental 1", Fim, 1, new HashSet<Guid> { maria.Id })],
            static opcoes => opcoes.ComparingRecordsByMembers());
    }

    [Fact(DisplayName = "Só com cadastro de inscrição cancelada, não há pré-análise a cobrar")]
    public async Task Listar_SoInscricaoCancelada_Vazio()
    {
        _cenario.InscricoesCanceladas.Add(_cenario.NovoCadastro(_cenario.Avaliadora("maria")).InscricaoId);

        (await ListarAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "Na banca encerrada não há pré-análise a cobrar, e os cadastros não são lidos")]
    public async Task Listar_BancaEncerrada_NaoLeCadastros()
    {
        _cenario.NovoCadastro(_cenario.Avaliadora("maria"));
        _cenario.BancasEncerradas.Add(_cenario.PreAnalise.Id);

        (await ListarAsync()).Should().BeEmpty();

        await _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ListarEmAnaliseNaChamadaAsync(default!, default);
    }

    [Theory(DisplayName = "Só o formulário que declara não aceitar envio com o cadastro em análise gera aviso")]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    [InlineData(null, 0)]
    public async Task Listar_DeclaracaoDoFormulario_SoONaoGeraLinha(bool? permite, int linhas)
    {
        _cenario.Publicar(permite, new FormularioPedidoDeTeste(Documentos));
        _cenario.NovoCadastro(_cenario.Avaliadora("maria"));

        (await ListarAsync()).Should().HaveCount(linhas);
    }

    [Fact(DisplayName = "Formulários com fins diferentes geram uma linha por fim, e o cadastro conta em cada um")]
    public async Task Listar_FinsDiferentes_UmaLinhaPorFim()
    {
        _cenario.Publicar(permite: false,
            new FormularioPedidoDeTeste(Documentos, Fim), new FormularioPedidoDeTeste(Renda, Fim.AddHours(-2)));
        _cenario.NovoCadastro(_cenario.Avaliadora("maria"), Documentos, Renda);
        _cenario.NovoCadastro(_cenario.Avaliadora("joao"), Documentos);

        (await ListarAsync()).Select(static linha => (linha.Fim, linha.Quantidade))
            .Should().Equal((Fim.AddHours(-2), 1), (Fim, 2));
    }

    [Fact(DisplayName = "Com o prazo prorrogado, vale o novo fim")]
    public async Task Listar_Prorrogado_ValeONovoFim()
    {
        _cenario.Publicar(permite: false, new FormularioPedidoDeTeste(Documentos, Fim.AddDays(-1)));
        _cenario.Retificar(new FormularioPedidoDeTeste(Documentos, Fim));
        _cenario.NovoCadastro(_cenario.Avaliadora("maria"));

        (await ListarAsync()).Select(static linha => linha.Fim).Should().Equal(Fim);
    }

    [Theory(DisplayName = "O fim do prazo vale do instante da conferência até o limite da maior antecedência, os dois inclusive")]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(48 * 3600, 1)]
    [InlineData((48 * 3600) + 1, 0)]
    [InlineData(-1, 0)]
    public async Task Listar_Periodo_LimitesInclusivos(int segundosAteOFim, int linhas)
    {
        _cenario.NovoCadastro(_cenario.Avaliadora("maria"));

        (await ListarAsync(Fim.AddSeconds(-segundosAteOFim))).Should().HaveCount(linhas);
    }

    [Fact(DisplayName = "Longe do fim do prazo, nenhum cadastro é lido")]
    public async Task Listar_LongeDoFim_NaoLeOsCadastros()
    {
        _cenario.NovoCadastro(_cenario.Avaliadora("maria"));

        (await ListarAsync(Fim.AddDays(-10))).Should().BeEmpty();

        await _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ListarEmAnaliseNaChamadaAsync(default!, default);
    }

    [Fact(DisplayName = "A banca que decide, e não pede reenvio, não gera aviso nem lê os cadastros")]
    public async Task Listar_BancaDeAnalise_NaoGeraLinha()
    {
        _cenario.NovoCadastro(_cenario.Avaliadora("maria"));

        (await ListarAsync(banca: _cenario.Banca with { BancaId = _cenario.Analise.Id })).Should().BeEmpty();

        await _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ListarEmAnaliseNaChamadaAsync(default!, default);
    }

    [Fact(DisplayName = "A chamada que não está mais publicada não gera aviso")]
    public async Task Listar_ChamadaForaDaLista_NaoGeraLinha()
    {
        _cenario.NovoCadastro(_cenario.Avaliadora("maria"));

        (await ListarAsync(banca: _cenario.Banca with { ChamadaId = Guid.CreateVersion7() })).Should().BeEmpty();
    }

    [Fact(DisplayName = "Não conta o cadastro da convocação excluída nem o de quem não enviou o formulário")]
    public async Task Listar_SemEnvioOuSemConvocacao_NaoConta()
    {
        DesignacaoNaBanca maria = _cenario.Avaliadora("maria");
        _cenario.ExcluirAConvocacao(_cenario.NovoCadastro(maria));
        CadastroNaBanca semEnvio = _cenario.NovoCadastro(maria);
        _cenario.Enviar(semEnvio);
        _cenario.NovoCadastro(maria);

        (await ListarAsync()).Select(static linha => linha.Quantidade).Should().Equal(1);
    }

    private async Task<IReadOnlyList<PreAnaliseSemConclusao>> ListarAsync(
        DateTimeOffset? instante = null, BancaNaChamada? banca = null)
    {
        DateTimeOffset agora = instante ?? Agora;
        ChamadasLidas lidas = await _cenario.LeituraDasChamadas.LerAsync(_cenario.ProcessoId, agora, CancellationToken.None);
        return await _cenario.PreAnalises.ListarAsync(
            lidas, banca ?? _cenario.Banca, new JanelaDeTempo(agora, agora.AddHours(48)), CancellationToken.None);
    }
}
