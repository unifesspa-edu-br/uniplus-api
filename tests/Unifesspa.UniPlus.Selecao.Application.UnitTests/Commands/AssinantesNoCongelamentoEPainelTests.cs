namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AssinantesNoCongelamentoEPainelTests
{
    [Fact]
    public async Task Painel_AssinanteInativa_ApresentaItemPendente()
    {
        ProcessoSeletivo processo = ProcessoComAssinantes();
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        ConfigurarInativa(servicos);
        servicos.Repositorio.ObterComConfiguracaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        ConformidadeProcessoSeletivoDto? painel = (await servicos.ConformidadeAsync(new ObterConformidadeProcessoSeletivoQuery(processo.Id))).Value;
        painel!.Itens.Should().Contain(item => item.Codigo == $"{AssinantesErrorCodes.Inativo}:fases[0].assinantes[0]" && !item.Ok);
    }

    [Fact]
    public async Task Publicar_CausasIndependentesDosAssinantes_DevolveNaOrdemCompleta()
    {
        ProcessoSeletivo processo = ProcessoComAssinantes();
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        ConfigurarInativa(servicos);
        (Result resposta, IEnumerable<object> eventos) = await servicos.PublicarAsync(processo.Id);
        resposta.Errors.Select(erro => (erro.Field, erro.Error.Code)).Should().Equal(
                ("/cronograma/fases/0/assinantes/0", AssinantesErrorCodes.Inativo), ("/cronograma/fases/0/assinantes/1", AssinantesErrorCodes.Repetido),
                ("/cronograma/fases/0/assinantes/2", AssinantesErrorCodes.NaoCadastrado));
        eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Publicar_CodigoComCaractereNulo_RecusaSemConsultarCodigo()
    {
        ProcessoSeletivo processo = ProcessoComAssinantes(["a\0b"]);
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        (Result resposta, IEnumerable<object> eventos) = await servicos.PublicarAsync(processo.Id);
        resposta.Errors.Should().Contain(erro => erro.Field == "/cronograma/fases/0/assinantes/0" && erro.Error.Code == AssinantesErrorCodes.NaoCadastrado);
        await servicos.CadastroDeAssinantes.Received().ListarPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(codigos => !codigos.Contains("a\0b")), Arg.Any<CancellationToken>());
        eventos.Should().BeEmpty();
    }

    private static void ConfigurarInativa(ServicosDoCongelamentoDeTeste servicos) =>
        servicos.CadastroDeAssinantes.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new AssinanteView("conta-ficticia-a", "Pessoa fictícia", UnidadesDeTeste.Ceps.OrigemId, false, false)]);

    private static ProcessoSeletivo ProcessoComAssinantes(IReadOnlyList<string>? codigos = null)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo de seleção");
        FaseCronograma original = processo.CronogramaFases[0];
        FaseCronograma fase = FaseComAssinantes(original, codigos);
        ConferenciasDasBancasPorChave conferencias = new(fase.BancasRequeridas.Select(static banca => new ConferenciaDaBancaDeclarada(
            banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", CadastrosVivos.IdentidadeDe("AC"))], [])));
        processo.DefinirCronogramaFases([fase], [], conferencias).IsSuccess.Should().BeTrue();
        return processo;
    }
    private static FaseCronograma FaseComAssinantes(FaseCronograma fase, IReadOnlyList<string>? codigos) => FaseCronograma.Reidratar(fase.Chave, fase.Id,
        new(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio,
            fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao, fase.OrganizadaEmChamadas)
        { Nome = fase.TipoFaseNome },
        new(fase.Ordem, fase.Inicio, fase.Fim, fase.UnidadeResponsavel) { NoMesmoMomentoDaAnterior = fase.NoMesmoMomentoDaAnterior },
        new([.. fase.Produtos], fase.RegraRecurso, [.. fase.TiposDeDecisao.Select(static tipo => tipo.Codigo())], fase.RegraDeHomologacao),
        [.. fase.BancasRequeridas], codigos ?? ["conta-ficticia-a", "conta-ficticia-a", "conta-ficticia-ausente"]);
}
