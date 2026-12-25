namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConvocadosDaBiopsicossocial;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ResumoEChamadasDosConvocadosTests
{
    private readonly CenarioDosConvocados _cenario = new();

    [Fact(DisplayName = "Quem informou duas deficiências conta uma vez no total e uma em cada tipo; quem não informou conta só no total")]
    public async Task Resumir_ContaPessoasETipos()
    {
        _cenario.QueInformou("FISICA", "VISUAL");
        _cenario.QueInformou("VISUAL");
        _cenario.Dados.Convocada(CenarioDosConvocados.Pcd);
        _cenario.Dados.ComDeficiencia(_cenario.Dados.Convocada(CenarioDosConvocados.ForaDaAvaliacao), "FISICA");

        ResumoDosConvocadosDaBiopsicossocialDto resumo = (await _cenario.ResumirAsync()).Value!;

        resumo.TotalDePessoas.Should().Be(3);
        resumo.TotaisPorDeficiencia.Should().Equal(new("FISICA", "FISICA", 1), new QuantidadePorDeficienciaDto("VISUAL", "VISUAL", 2));
        resumo.Modalidades.Select(static modalidade => modalidade.Codigo).Should().Equal(CenarioDosConvocados.Pcd);
    }

    [Fact(DisplayName = "O tipo de deficiência que ninguém informou vem com zero")]
    public async Task Resumir_TipoSemNinguem_VemComZero()
    {
        _cenario.Dados.Convocada(CenarioDosConvocados.Pcd);

        (await _cenario.ResumirAsync()).Value!.TotaisPorDeficiencia.Should()
            .Equal(new("FISICA", "FISICA", 0), new QuantidadePorDeficienciaDto("VISUAL", "VISUAL", 0));
    }

    [Fact(DisplayName = "O resumo registra o pedido antes de ler a deficiência e não lê número nem nome")]
    public async Task Resumir_RegistraAntesDeLer()
    {
        _cenario.QueInformou("VISUAL");

        await _cenario.ResumirAsync();

        Received.InOrder(() =>
        {
            _ = _cenario.Verificador.RegistrarDesfechoAsync(Arg.Any<IReadOnlyCollection<DecisaoDeAcesso>>(), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
            _ = _cenario.Dados.Dados.Respostas.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>());
        });
        _cenario.Dados.Numeros.ReceivedCalls().Should().BeEmpty();
        _cenario.Dados.Identificacao.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "As chamadas vêm na ordem do número, sem a futura nem a que não tem convocado em modalidade atendida")]
    public async Task ListarChamadas_SoAsQueTemConvocados()
    {
        ChamadaPublicadaView primeira = ComConvocado(CenarioDosConvocados.Pcd);
        ComConvocado(CenarioDosConvocados.ForaDaAvaliacao);
        _cenario.Dados.PublicarChamada();
        ChamadaPublicadaView quarta = ComConvocado(CenarioDosConvocados.Pcd);
        ChamadaPublicadaView futura = ComConvocado(CenarioDosConvocados.Pcd) with { PublicadaEm = CenarioDaIndicacao.Agora.AddTicks(1) };
        _cenario.Dados.Chamadas.DoProcessoAsync(default, default).ReturnsForAnyArgs([futura, quarta, .. await AsOutrasAsync(quarta, futura)]);

        ChamadasDaBiopsicossocialDto chamadas = (await _cenario.ListarChamadasAsync()).Value!;

        chamadas.Chamadas.Should().Equal(new ChamadaDaConvocacaoDto(primeira.ChamadaId, primeira.Numero), new ChamadaDaConvocacaoDto(quarta.ChamadaId, quarta.Numero));
    }

    [Fact(DisplayName = "A chamada cuja versão do edital não tem a avaliação fica de fora, mesmo que a versão vigente tenha")]
    public async Task ListarChamadas_VersaoSemAAvaliacao_FicaDeFora()
    {
        CenarioDosConvocados cenario = new(publicar: false);
        cenario.Dados.ComEtapas(CenarioDaIndicacao.Etapa(2, cenario.Heteroidentificacao));
        cenario.Dados.Convocada(CenarioDosConvocados.Pcd);
        cenario.Dados.ComEtapas(CenarioDaIndicacao.Etapa(1, cenario.Biopsicossocial), CenarioDaIndicacao.Etapa(2, cenario.Heteroidentificacao));

        (await cenario.ListarChamadasAsync()).Value!.Chamadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem falta dado para saber se passa fica fora da relação e do resumo, e só a quantidade vai ao registro técnico")]
    public async Task Consultas_DadoAusente_FicaDeForaESoAQuantidadeVaiAoLog()
    {
        CenarioDosConvocados cenario = new(publicar: false);
        cenario.Dados.ComEtapas(cenario.Dados.EtapaPorCorOuRaca(1, cenario.Biopsicossocial));
        ConvocacaoView passa = cenario.QueInformou("VISUAL");
        cenario.Dados.CorOuRacaPassaASer(passa, "PARDA");
        ConvocacaoView semDado = cenario.DeNome(PersonasDeTeste.NomeKevinCarvalho);

        (await cenario.ListarAsync()).Value!.Itens.Select(static item => item.ConvocacaoId).Should().Equal(passa.Id);
        (await cenario.ResumirAsync()).Value!.TotalDePessoas.Should().Be(1);

        cenario.Log.Registros.Should().HaveCount(2).And.OnlyContain(registro => registro.Propriedades["Quantidade"]!.Equals(1)
            && !registro.Mensagem.Contains(semDado.Id.ToString()) && !registro.Mensagem.Contains(semDado.InscricaoId.ToString())
            && registro.Propriedades.Count == 3);
    }

    [Fact(DisplayName = "Com duas etapas de avaliação biopsicossocial, a pessoa das duas aparece uma vez")]
    public async Task Listar_DuasAvaliacoes_UmaLinhaPorPessoa()
    {
        CenarioDosConvocados cenario = new(publicar: false);
        BancaDaEtapa outra = cenario.Dados.Banca("outra_bio", TipoDeBanca.AvaliacaoBiopsicossocial, CenarioDosConvocados.Pcd);
        cenario.Dados.ComEtapas(CenarioDaIndicacao.Etapa(1, cenario.Biopsicossocial), CenarioDaIndicacao.Etapa(2, outra));
        ConvocacaoView pessoa = cenario.QueInformou("VISUAL");

        (await cenario.ListarAsync()).Value!.Itens.Select(static item => item.ConvocacaoId).Should().Equal(pessoa.Id);
        (await cenario.ResumirAsync()).Value!.TotalDePessoas.Should().Be(1);
    }

    private ChamadaPublicadaView ComConvocado(string modalidade)
    {
        ChamadaPublicadaView chamada = _cenario.Dados.PublicarChamada();
        _cenario.Dados.Convocada(modalidade);
        return chamada;
    }

    private async Task<IEnumerable<ChamadaPublicadaView>> AsOutrasAsync(params ChamadaPublicadaView[] menos) =>
        (await _cenario.Dados.Chamadas.DoProcessoAsync(_cenario.Dados.ProcessoId, CancellationToken.None))
            .ExceptBy(menos.Select(static chamada => chamada.ChamadaId), static chamada => chamada.ChamadaId);
}
