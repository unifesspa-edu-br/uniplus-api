namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class IdentificadoresNaResolucaoDosValoresTests
{
    [Fact]
    public void Resolver_SemValoresVigentes_IdentificaFormulario()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        FatoColetado item = FatoColetadoDeTeste.Coletando("COR_RACA", 0).DoTipo(TipoDeCampo.EscolhaUnica).Construir();
        processo.DefinirItens([item]).IsSuccess.Should().BeTrue();
        Result<IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>> resultado =
            ResolvedorValoresSelecionaveisCongelados.Resolver(processo, CatalogoSemValoresAtivos());
        FieldError recusa = IdentificacaoDosItensDaCausa.Identificar(resultado.Errors, processo.Declaracao())
            .Single(c => c.Error.Code == "ProcessoSeletivo.FatoColetadoSemValoresOfertados");
        recusa.Field.Should().Be("formularios[0].itens[29].fatoCodigo");
        recusa.Identificadores.Should().Equal(new IdentificadorDoItem("formularios", "INSCRICAO"));
    }

    [Fact]
    public void Resolver_OpcoesDeOutroDominio_IdentificaFormulario()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirItens([Campo("OPCAO_B", 0, []), Campo("OPCAO_C", 1, ["OPCAO_B"])], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();
        Opcoes(processo, "OPCAO_B", "MEDICINA", "DIREITO");
        Opcoes(processo, "OPCAO_C", "MEDICINA");
        Dictionary<string, FatoCandidatoView> catalogo = new[] { "OPCAO_B", "OPCAO_C" }.ToDictionary(c => c, FatoDoProcesso, StringComparer.Ordinal);
        Result<IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>> resultado = ResolvedorValoresSelecionaveisCongelados.Resolver(processo, catalogo);
        FieldError recusa = IdentificacaoDosItensDaCausa.Identificar(resultado.Errors, processo.Declaracao()).Single(c => c.Error.Code == ItemFormularioErrorCodes.OpcoesDeOutroDominio);
        recusa.Field.Should().Be("formularios[0].itens[1].restricoes");
        recusa.Identificadores.Should().Equal(new IdentificadorDoItem("formularios", "HABILITACAO"));
    }

    private static ProcessoSeletivo NovoProcesso() => ProcessoSeletivo.Criar(
        "Processo", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
        LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

    private static FatoColetado Campo(string codigo, int ordem, string[] fontes) => FatoColetadoDeTeste.Coletando(codigo, ordem)
        .DoTipo(TipoDeCampo.EscolhaUnica).ComObrigatoriedade(Obrigatoriedade.Sempre).ComOrigem(OrigemValoresColeta.OpcoesDoProcesso)
        .ComRestricoes(fontes.Length == 0 ? [] : [new OpcoesDasRespostas(fontes)]).Construir();

    private static void Opcoes(ProcessoSeletivo processo, string fato, params string[] codigos) =>
        processo.DefinirOpcoesDeclaradas(fato, [.. codigos.Select((codigo, ordem) => OpcaoDeclaradaFato.Criar(fato, codigo, codigo, ordem).Value!)])
            .IsSuccess.Should().BeTrue();

    private static FatoCandidatoView FatoDoProcesso(string codigo) => FatoCitadoDeTeste.FatoDoCatalogo(TipoDoDado.Opcao, "PESSOAL") with
    {
        Codigo = codigo,
        Binding = $"CAMPO_FORMULARIO:{codigo}",
        Cardinalidade = CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores),
        FonteValores = CodigoComRotulo<FonteValoresFato>.De(FonteValoresFato.OpcoesDoProcesso),
    };

    private static Dictionary<string, FatoCandidatoView> CatalogoSemValoresAtivos()
    {
        Dictionary<string, FatoCandidatoView> catalogo = CatalogoDoConjuntoBasico.Fatos.ToDictionary(static f => f.Codigo, StringComparer.Ordinal);
        FatoCandidatoView fato = catalogo["COR_RACA"];
        catalogo["COR_RACA"] = fato with { ValoresDominioDeclarados = [.. fato.ValoresDominioDeclarados!.Select(static v => v with { Ativo = false })] };
        return catalogo;
    }
}
