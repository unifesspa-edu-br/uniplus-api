namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A retificação parte da exportação da versão vigente: depois de o congelamento recopiar o conjunto básico, a causa sobre o item do
/// autor aponta a posição que ele tem no documento exportado, e a causa sobre o item que a recópia acrescentou aponta a lista de itens.
/// </summary>
public sealed class RetificacaoComConjuntoBasicoAntigoTests
{
    private const string Lista = "formularios[0].itens";

    private static int PosicaoNoFormulario(ProcessoSeletivo processo, string dado) =>
        processo.Declaracao().Coleta.Itens.OrderBy(static i => i.Ordem).Select(static i => i.DadoCodigo).ToList().IndexOf(dado);

    private static void Recopiar(ProcessoSeletivo processo)
    {
        ProtecaoVigenteDasExigencias protecao = new(new Dictionary<string, ClassificacaoDeProtecao>(),
            new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>());
        ConjuntoBasicoReconferido conferido = ReconferenciaDoConjuntoBasico.Reconferir(
            processo, ContextoDoCatalogo.De(processo, CatalogoDoConjuntoBasico.Dados), null);
        processo.RecopiarAoCongelar(new(new Dictionary<string, CopiaDoItemNoCatalogo>(), new HashSet<string>(),
            new Dictionary<Guid, UnidadeResponsavelSnapshot>(), protecao, MunicipiosConferidosNoGeo.Nenhum, new Dictionary<Guid, PadraoDeArquivoDoTipo>(), conferido.Conjunto))
            .IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Na retificação, a causa do item do autor aponta a posição dele no documento exportado e a do item acrescentado aponta a lista")]
    public void OrigemDasCausas_ConjuntoAntigoRecopiado_ApontaOQueExisteNoDocumentoExportado()
    {
        DadoColetado doAutor = DadoColetadoDeTeste.Coletando("BAIXA_RENDA", ConjuntoBasicoDaInscricao.Itens.Count - 3)
            .ComRotulo("Baixa renda").NaSecao(FormularioDeTeste.Secao).Construir();
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao, [.. FormularioDeTeste.DadosBasicosDeAntesDosDadosDeGenero(), doAutor])
            .IsSuccess.Should().BeTrue();
        int noDocumento = PosicaoNoFormulario(processo, "BAIXA_RENDA");
        JsonObject enviado = DocumentoComOsItens(processo);
        RetificacaoPeloDocumento origem = new(null!, DocumentoDaRetificacao.DoProcesso(AlteracoesDoDocumento.Nenhuma, new PeriodosRetificados([], []), processo, DeclaracoesDoDocumentoLidas.De(enviado), enviado));

        Recopiar(processo);

        ConferirOrigemDasCausas(processo, origem, noDocumento);
    }

    private static JsonObject DocumentoComOsItens(ProcessoSeletivo processo) => new()
    {
        ["formularios"] = new JsonArray(new JsonObject
        {
            ["codigo"] = processo.Formularios[0].Codigo.Valor,
            ["itens"] = new JsonArray([.. processo.Declaracao().Coleta.Itens.OrderBy(static item => item.Ordem)
                .Select(static item => new JsonObject { ["codigoDoDado"] = item.DadoCodigo })]),
        }),
    };

    private static void ConferirOrigemDasCausas(ProcessoSeletivo processo, RetificacaoPeloDocumento origem, int noDocumento)
    {
        ConfiguracaoDeclarada declaracao = processo.Declaracao();
        int depois = PosicaoNoFormulario(processo, "BAIXA_RENDA");
        int acrescentado = PosicaoNoFormulario(processo, "SEXO_CIVIL");
        IReadOnlyList<FieldError> causas = PonteiroNoDocumento.Converter(
            [new FieldError($"{Lista}[{depois}].dadoCodigo", new DomainError("A.Autor", "autor")), new FieldError($"{Lista}[{acrescentado}].dadoCodigo", new DomainError("A.Novo", "novo"))],
            origem.OrigemDasCausas(declaracao));
        causas[0].Field.Should().Be($"/formularios/0/itens/{noDocumento}/codigoDoDado");
        causas[1].Field.Should().Be("/formularios/0/itens");
    }
}
