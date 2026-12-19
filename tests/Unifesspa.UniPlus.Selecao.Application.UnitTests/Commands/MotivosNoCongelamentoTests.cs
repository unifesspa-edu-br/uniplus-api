namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDeRecusaNoCongelamento;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.MotivoDeTeste;

/// <summary>
/// Os motivos escolhidos nas operações que congelam a versão (UNI-REQ-0122): o motivo desativado no cadastro depois de escolhido
/// recusa a versão que o leva; o texto publicado é o da cópia feita na escolha, e a conferência não a refaz do cadastro.
/// </summary>
public sealed class MotivosNoCongelamentoTests
{
    [Fact(DisplayName = "A publicação recusa o motivo escolhido que foi desativado no cadastro, citando a fase e o código")]
    public async Task Publicar_MotivoDesativadoDepoisDeEscolhido_Recusa()
    {
        CenarioDeRecusaNoCongelamento cenario = Para(OperacaoQueCongela.Publicar);
        (MotivoDeDecisao origem, MotivoDeDecisaoDoProcesso escolhido) = EscolherNaPrimeiraFase(cenario);
        origem.Desativar();
        LerEscolha(cenario, new MotivoEscolhidoComOrigem(escolhido, origem));

        (Result resposta, IEnumerable<object> eventos) = await cenario.ExecutarAsync();

        FieldError recusa = resposta.Errors.Should().ContainSingle().Subject;
        recusa.Error.Code.Should().Be(MotivoDeDecisaoErrorCodes.MotivoDesativado);
        recusa.Field.Should().MatchRegex(@"^/motivosDeDecisao/\d+$");
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "A publicação não refaz a cópia da descrição: o texto publicado é o da escolha, mesmo que o cadastro mude depois")]
    public async Task Publicar_DescricaoAlteradaNoCadastro_NaoMudaOTextoDaEscolha()
    {
        CenarioDeRecusaNoCongelamento cenario = Para(OperacaoQueCongela.Publicar);
        (MotivoDeDecisao origem, MotivoDeDecisaoDoProcesso escolhido) = EscolherNaPrimeiraFase(cenario);
        string descricaoEscolhida = escolhido.Descricao;
        origem.Atualizar("Redação nova, posterior à escolha.").IsSuccess.Should().BeTrue();
        LerEscolha(cenario, new MotivoEscolhidoComOrigem(escolhido, origem));

        (Result resposta, _) = await cenario.ExecutarAsync();

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        escolhido.Descricao.Should().Be(descricaoEscolhida);
    }

    // A fase declara o tipo de decisão do motivo, que a conferência exige; a escolha é de um lugar que o processo tem.
    private static (MotivoDeDecisao Origem, MotivoDeDecisaoDoProcesso Escolhido) EscolherNaPrimeiraFase(CenarioDeRecusaNoCongelamento cenario)
    {
        ProcessoSeletivo processo = cenario.Processo;
        FaseCronograma primeira = processo.CronogramaFases[0];
        FaseCronograma alterada = ComRecursoDaIsencao(primeira);
        ConferenciasDasBancasPorChave conferencias = new(alterada.BancasRequeridas.Select(static banca =>
            new ConferenciaDaBancaDeclarada(banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", CadastrosVivos.IdentidadeDe("AC"))], [])));
        processo.DefinirCronogramaFases([alterada, .. processo.CronogramaFases.Skip(1)], [], conferencias).IsSuccess.Should().BeTrue();
        MotivoDeDecisao origem = Motivo();

        return (origem, Escolhido(processo, LugarDaPrimeiraFase(processo), origem));
    }

    private static FaseCronograma ComRecursoDaIsencao(FaseCronograma primeira)
    {
        RegraRecursoFase recurso = primeira.RegraRecurso!;
        RegraRecursoFase regra = RegraRecursoFase.Criar(recurso.Regra,
            ParametrosDoRecursoDeTeste.Declarados() with { FormularioCodigo = HomologacaoDasInscricoesDeTeste.FormularioDoRecurso },
            recurso.ProdutoAncoraId, ProcedimentosDeRecurso.De([
                .. recurso.Procedimentos.Itens,
                ProcedimentoDeRecursoDeclarado.De(TipoMotivoDeDecisao.IsencaoDaTaxa, null, RegrasDoCatalogoDeTeste.Recorrecao.Referencia()),
            ])).Value!;
        return FaseCronograma.Reidratar(primeira.Chave, primeira.Id,
            OrigensDoTipoDeFaseDeTeste.Da(primeira.TipoFaseOrigemId, primeira.Codigo, primeira.OrigemData, primeira.AgrupaEtapas,
                primeira.PermitePedidoDeReenvio, primeira.ColetaInscricao, primeira.ColetaSolicitacaoIsencao).ComNome(primeira.TipoFaseNome),
            new(primeira.Ordem, primeira.Inicio, primeira.Fim, primeira.UnidadeResponsavel),
            new([.. primeira.Produtos], regra, [.. primeira.TiposDeDecisao.Select(static tipo => tipo.Codigo()), TipoMotivoDeDecisao.IsencaoDaTaxa.Codigo()], primeira.RegraDeHomologacao),
            [.. primeira.BancasRequeridas, BancasDeTeste.DeRecursosDaFase()]);
    }

    // Além do motivo do teste, o processo escolhe os que cobrem as decisões que a conferência exige.
    private static void LerEscolha(CenarioDeRecusaNoCongelamento cenario, params MotivoEscolhidoComOrigem[] escolha) =>
        cenario.Servicos.MotivosEscolhidos.ListarEscolhaAtualComOrigemAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([.. MotivosDeDecisaoDoProcessoDeTeste.Escolha(cenario.Processo), .. escolha]);
}
