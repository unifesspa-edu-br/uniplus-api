namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O dado do vínculo ativo de graduação, que vem do SIGAA, e a fase de habilitação em que ele fica conhecido.</summary>
internal static class VinculoComAUnifesspaDeTeste
{
    internal const string Codigo = "VINCULO_ATIVO_GRADUACAO_UNIFESSPA";

    internal const string Fase = "HABILITACAO";

    internal const string Formulario = "FORMULARIO_DA_HABILITACAO";

    internal static DadoCandidatoView Dado { get; } = CatalogoDoConjuntoBasico.Dados[0] with
    {
        Codigo = Codigo,
        Nome = "Vínculo ativo de graduação na Unifesspa",
        Dominio = CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao),
        Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Integracao),
        Cardinalidade = CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
        ValoresDominio = null,
        ValoresDominioDeclarados = null,
        PontoResolucao = Fase,
        Binding = $"INTEGRACAO:{Codigo}",
        FonteValores = null,
        Formato = null,
        ProtecaoAprovada = true,
    };

    /// <summary>Acrescenta ao processo a fase de habilitação, depois da única que ele tem, com o formulário obrigatório dela.</summary>
    internal static void AcrescentarHabilitacao(ProcessoSeletivo processo)
    {
        FaseCronograma anterior = processo.CronogramaFases.Single();
        FaseCronograma habilitacao = FaseCronograma.Criar(ChaveLocal.Criar("habilitacao").Value!,
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), Fase, OrigemDataFase.NoEdital, agrupaEtapas: false,
                permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false).ComChamadas(true),
            new DecisoesDeCronogramaDaFase(2, anterior.Inicio, anterior.Inicio!.Value.AddDays(6), UnidadesDeTeste.Ceps),
            new PublicacoesDaFase(Produtos: [], RegraRecurso: null), []).Value!;
        processo.DefinirCronogramaFases([anterior, habilitacao], [], new([])).IsSuccess.Should().BeTrue();
        processo.DefinirFormulario(new(CodigoDoFormulario.Criar(Formulario).Value!, habilitacao.Id, Obrigatorio: true), null,
            FormularioDeTeste.Paginas(), null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
    }
}
