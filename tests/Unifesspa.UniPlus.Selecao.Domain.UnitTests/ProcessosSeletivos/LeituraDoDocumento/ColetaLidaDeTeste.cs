namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using System.Globalization;
using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

/// <summary>
/// A coleta, a divulgação, a taxa e os cadastros que os testes da leitura da coleta montam: o que não declaram tem o valor de um
/// formulário completo e conforme, de uma fase que não coleta inscrição e de um dado numérico obrigatório.
/// </summary>
internal static class ColetaLidaDeTeste
{
    internal const string Renda = "RENDA_FAMILIAR";
    internal const string Escolaridade = "ESCOLARIDADE";
    internal const string RendaDoMembro = "RENDA_DO_MEMBRO";
    internal const string BaixaRenda = "PERFIL_BAIXA_RENDA";
    internal const string FaseDeResultado = "resultado";
    internal const string Pagina = "DADOS";
    internal const string Formulario = "COMPLEMENTO";

    internal static CadastrosCitadosNoDocumento CadastrosDaColeta(bool copiaDaRendaCompleta = true) => new(LidoEm)
    {
        Catalogo = new()
        {
            DadosDoCandidato = new Dictionary<string, DadoDoCandidatoCitado>
            {
                [Renda] = Dado(Renda, TipoDoDado.Numerico, copiaDaRendaCompleta),
                [Escolaridade] = Dado(Escolaridade, TipoDoDado.Opcao),
                [RendaDoMembro] = Dado(RendaDoMembro, TipoDoDado.Numerico),
                [BaixaRenda] = Dado(BaixaRenda, TipoDoDado.SimOuNao),
            },
        },
    };

    internal static DadoDoCandidatoCitado Dado(string codigo, TipoDoDado tipo, bool copiaCompleta = true) =>
        new(
            new DadoDoCatalogo(
                codigo, codigo, tipo, QuantidadeDeValores.ValorUnico, OrigemDado.Declarado, $"CAMPO_FORMULARIO:{codigo}", null, EscopoDado.Candidato, true, [], false),
            copiaCompleta ? ProtecaoDoDadoDeTeste.Copia() : ProtecaoDoDadoDeTeste.Copia() with { HipoteseLegal = string.Empty });

    internal static VersaoTermoEscolhida Termo(string codigo, int numero) =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), codigo, numero, new ConteudoDaVersaoDoTermo("Declaração de veracidade", "Declaro que as informações são verdadeiras.", "Lei nº 9.784/1999", new string('a', 64)));

    internal static FaseNoDocumento[] Fases() => [Fase(0, "inscricao", "INSCRICAO"), Fase(1, FaseDeResultado, "RESULTADO")];

    internal static ColetaLida Ler(params FormularioNoDocumento[] formularios) => Ler(new DeclaracoesDoDocumento(Identificacao(), Fases()) { Formularios = formularios }, CadastrosDaColeta());

    internal static ColetaLida Ler(DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros) =>
        ColetaLida.Ler(declaracoes, cadastros, LeituraDasFases.Ler(declaracoes.Fases, Cadastros()));

    internal static ColetaLida Ler(CadastrosCitadosNoDocumento cadastros, params FormularioNoDocumento[] formularios) =>
        Ler(new DeclaracoesDoDocumento(Identificacao(), Fases()) { Formularios = formularios }, cadastros);

    internal static ColetaLida LerCalculos(params CalculoNoDocumento[] calculos) =>
        Ler(new DeclaracoesDoDocumento(Identificacao(), Fases()) { CalculosDosDados = calculos }, CadastrosDaColeta());

    internal static FormularioNoDocumento DoFormulario(int posicao, string? codigo = Formulario, string? fase = FaseDeResultado) =>
        new(posicao, codigo, fase)
        {
            Obrigatorio = true,
            Titulo = "Informações complementares",
            Paginas = [new(0, Pagina, "SECAO") { Titulo = "Dados do candidato" }, new(1, "REVISAO", "BLOCO") { Bloco = "REVISAO_E_ACEITE", Titulo = "Revisão e aceite" }],
        };

    internal static FormularioNoDocumento ComItens(this FormularioNoDocumento formulario, params ItemNoDocumento[] itens) => formulario with { Itens = itens };

    internal static FormularioNoDocumento ComGrupos(this FormularioNoDocumento formulario, params GrupoNoDocumento[] grupos) => formulario with { Grupos = grupos };

    internal static FormularioNoDocumento ComTermos(this FormularioNoDocumento formulario, params TermoNoDocumento[] termos) => formulario with { Termos = termos };

    internal static ItemNoDocumento Item(int posicao, string? dado, int ordem) =>
        new(posicao, dado, Pagina, ordem.ToString(CultureInfo.InvariantCulture)) { Rotulo = "Pergunta ao candidato", Obrigatoriedade = new("SEMPRE", null), PedirConfirmacao = false };

    internal static ItemNoDocumento ComOpcoes(this ItemNoDocumento item, params OpcaoNoDocumento[] opcoes) => item with { Opcoes = opcoes };

    internal static GrupoNoDocumento Grupo(int posicao, string? codigo, int ordem, params ItemNoDocumento[] campos) =>
        new(posicao, codigo, Pagina, ordem.ToString(CultureInfo.InvariantCulture))
        {
            Rotulo = "Pessoas da família",
            Minimo = "0",
            Maximo = "5",
            IncluiCandidato = false,
            Obrigatoriedade = new("SEMPRE", null),
            Subitens = [.. campos.Select(static campo => campo with { PaginaCodigo = null })],
        };

    internal static TermoNoDocumento TermoExigido(int posicao, string? codigo, string? termo, int? versao) =>
        new(posicao, codigo, termo, versao?.ToString(CultureInfo.InvariantCulture)) { Obrigatoriedade = new("SEMPRE", null) };

    internal static CalculoNoDocumento Calculo(int posicao, string? dado, params RegraDoCalculoNoDocumento[] regras) =>
        new(posicao, dado) { Regras = regras };

    internal static RegraDoCalculoNoDocumento Quando(int posicao, string citado, decimal limite) =>
        new(posicao, null, [[new(citado, "MENOR_IGUAL", JsonSerializer.SerializeToElement(limite))]]);

    internal static (string? Ponteiro, string Codigo)[] Causas(ColetaLida lida) =>
        [.. lida.Origem.PartesRecusadas.Select(static parte => (parte.Causa.Field, parte.Causa.Error.Code))];
}
