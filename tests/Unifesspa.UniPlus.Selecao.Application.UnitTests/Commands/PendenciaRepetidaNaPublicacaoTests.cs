namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PendenciaRepetidaNaPublicacaoTests
{
    [Fact]
    public async Task Publicar_CampoOpcionalCitadoPorNegacaoEAgregado_RecusaCampoUmaVezEGrupo()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo com grupo");
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao, [], [Grupo()]).IsSuccess.Should().BeTrue();
        processo.DefinirRegrasDerivacao([Derivacao()]).IsSuccess.Should().BeTrue();
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo).ComCatalogoDeDados(Catalogo());

        ConformidadeProcessoSeletivoDto painel = await servicos.Avaliacao().AvaliarAsync(processo, CancellationToken.None);
        (Result resposta, _) = await servicos.PublicarAsync(processo.Id);

        ConferirRecusas(resposta);
        painel.Itens.Single(static item => item.Codigo == "formulario_campo_opcional_alimenta_regra").Ok.Should().BeFalse();
    }

    private static void ConferirRecusas(Result resposta)
    {
        FieldError[] recusas = [.. resposta.Errors.Where(static e => e.Error.Code == ItemFormularioErrorCodes.OpcionalQueAlimentaRegra)];
        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("/formularios", ItemFormularioErrorCodes.OpcionalQueAlimentaRegra), (null, ItemFormularioErrorCodes.OpcionalQueAlimentaRegra));
        recusas[0].Error.Message.Should().Contain("campo 'MEMBRO_RURAL'");
        recusas[1].Error.Message.Should().Contain("grupo 'GRUPO_RURAL'");
    }

    private static GrupoColetado Grupo() => GrupoColetadoDeTeste.Agrupando("GRUPO_RURAL", 0)
        .NaSecao(FormularioDeTeste.Secao).ComObrigatoriedade(Obrigatoriedade.Nunca)
        .ComCampos(DadoColetadoDeTeste.Coletando("MEMBRO_RURAL", 0).ComObrigatoriedade(Obrigatoriedade.Nunca).Construir()).Construir();

    private static ConfiguracaoDerivacaoDado Derivacao() => ConfiguracaoDerivacaoDado.Criar("RESULTADO_RURAL",
        [RegraDerivacaoConfigurada.Criar(0, "SIM",
            [CondicaoRegraDerivacao.Criar(0, "MEMBRO_RURAL", Operador.Diferente, JsonSerializer.SerializeToElement(true)).Value!,
             CondicaoRegraDerivacao.Criar(0, "RURAL_NA_FAMILIA", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]).Value!]).Value!;

    private static IDadoCandidatoReader Catalogo()
    {
        DadoCandidatoView modelo = CatalogoDoConjuntoBasico.Dados.Single(static d => d.Codigo == "DESEJA_NOME_SOCIAL");
        DadoCandidatoView membro = modelo with { Codigo = "MEMBRO_RURAL", Binding = "CAMPO_FORMULARIO:MEMBRO_RURAL", Escopo = CodigoComRotulo<EscopoDado>.De(CatalogoDe<EscopoDado>.Obter("MEMBRO_GRUPO")) };
        DadoCandidatoView agregado = modelo with { Codigo = "RURAL_NA_FAMILIA", Binding = "RESUMO_DE_GRUPO:MEMBRO_RURAL", Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado) };
        IDadoCandidatoReader leitor = Substitute.For<IDadoCandidatoReader>();
        leitor.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com([membro, agregado]));
        return leitor;
    }
}
