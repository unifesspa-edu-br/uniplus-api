namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static LeituraPelaRotaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class FormasDoMesmoDocumentoNoCadastroAbertoTests(CascadingFixture fixture)
{
    private const string Cor = "COR_RACA";
    private const string Sexo = "SEXO_CIVIL";
    private const string Familia = "COMPOSICAO_FAMILIAR";

    [Theory(DisplayName = "No cadastro aberto, só aparece como dispensado o documento que nenhuma das formas dele pediu")]
    [InlineData("MASCULINO", "BRANCA", "", "Documento A obrigatória; Documento B obrigatória")]
    [InlineData("FEMININO", "BRANCA", "SEXO_CIVIL: Documento B", "Documento A obrigatória")]
    [InlineData("MASCULINO", "INDIGENA", "", "Documento A facultativa; Documento B facultativa")]
    [InlineData("FEMININO", "INDIGENA", "SEXO_CIVIL: Documento B", "Documento A facultativa")]
    public async Task Abrir_DocumentosEmDuasFormas(string sexo, string cor, string dispensados, string pedidos)
    {
        await using ArquivosDoCadastroDeTeste cenario = await ArquivosDoCadastroDeTeste.CriarNaAnaliseDocumentalAsync(fixture, DoisDocumentos());
        CadastroComArquivos cadastro = await cenario.NovoAsync(await cenario.Leitura.HabilitarAsync());
        await cenario.ResponderAsync(cadastro, Sexo, sexo);
        await cenario.ResponderAsync(cadastro, Cor, cor);

        JsonElement aberto = await cenario.Leitura.CorpoAsync(Cadastro(cadastro.CadastroId), "cadastro-da-banca-aberto");

        (Dispensados(aberto), Pedidos(aberto)).Should().Be((dispensados, pedidos));
    }

    [Fact(DisplayName = "No cadastro aberto, o documento que a pessoa candidata entrega uma vez não aparece como dispensado na vez dela na família")]
    public async Task Abrir_CandidataTambemMembroDaFamilia()
    {
        await using ArquivosDoCadastroDeTeste cenario =
            await ArquivosDoCadastroDeTeste.CriarNaAnaliseDocumentalAsync(fixture, DocumentosDaCandidataEDaFamilia(), DeclararFamilia);
        CadastroComArquivos cadastro = await cenario.NovoAsync(await cenario.Leitura.HabilitarAsync());
        await cenario.IncluirMembroAsync(cadastro, Familia, "candidata", 0, CandidatoComoMembro.ProprioCandidato);
        await cenario.IncluirMembroAsync(cadastro, Familia, "mae", 1, "MAE");

        JsonElement aberto = await cenario.Leitura.CorpoAsync(Cadastro(cadastro.CadastroId), "cadastro-da-banca-aberto");

        // Só o documento C, que ninguém pede a ela fora do grupo, gera linha na ocorrência dela.
        (Dispensados(aberto), Pedidos(aberto)).Should().Be(($"{CandidatoComoMembro.DadoParentesco} candidata: Documento C",
            "Documento A obrigatória; Documento A obrigatória; Documento B obrigatória; Documento B obrigatória; Documento C obrigatória"));
    }

    // A e B são pedidos à pessoa candidata e a cada outro membro; C, só aos outros membros.
    private static FormaExigida[] DocumentosDaCandidataEDaFamilia()
    {
        (Guid a, Guid b, Guid c) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        (string, Operador, string) outroMembro = (CandidatoComoMembro.DadoParentesco, Operador.Diferente, CandidatoComoMembro.ProprioCandidato);
        return
        [
            new(Forma(a, "A", obrigatoria: true)), new(Forma(a, "A", obrigatoria: true, outroMembro), Familia),
            new(Forma(b, "B", obrigatoria: true)), new(Forma(b, "B", obrigatoria: true, outroMembro), Familia),
            new(Forma(c, "C", obrigatoria: true, outroMembro), Familia),
        ];
    }

    private static void DeclararFamilia(ProcessoSeletivo processo)
    {
        GrupoColetado familia = GrupoColetadoDeTeste.Agrupando(Familia, 0)
            .ComOcorrencias(1, 10)
            .IncluindoOCandidato()
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComCampos(DadoColetadoDeTeste.Coletando(CandidatoComoMembro.DadoParentesco, 0).ComRotulo("Parentesco").DeTexto("LIVRE")
                .ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao("PESSOAL").Construir())
            .Construir();
        Result definido = processo.DefinirItens([], grupos: [familia]);
        definido.IsSuccess.Should().BeTrue(definido.Error?.Message);
    }

    // O documento A é obrigatório para quem não é indígena e facultativo para quem é; o B segue o mesmo corte e só vale para um sexo.
    private static FormaExigida[] DoisDocumentos()
    {
        (Guid a, Guid b) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        (string, Operador, string) indigena = (Cor, Operador.Igual, "INDIGENA"), naoIndigena = (Cor, Operador.Diferente, "INDIGENA");
        (string, Operador, string) masculino = (Sexo, Operador.Igual, "MASCULINO");
        return
        [
            new(Forma(a, "A", obrigatoria: true, naoIndigena)), new(Forma(a, "A", obrigatoria: false, indigena)),
            new(Forma(b, "B", obrigatoria: true, masculino, naoIndigena)), new(Forma(b, "B", obrigatoria: false, masculino, indigena)),
        ];
    }

    private static Func<DocumentoExigidoDeTeste, DocumentoExigidoDeTeste> Forma(
        Guid tipo, string letra, bool obrigatoria, params (string Dado, Operador Operador, string Valor)[] condicoes) =>
        partida =>
        {
            DocumentoExigidoDeTeste exigencia = partida.ComTipoDeOrigem(tipo).ComTipo($"DOCUMENTO_{letra}", $"Documento {letra}", "OUTROS")
                .ComObrigatorio(obrigatoria);
            return condicoes.Length == 0 ? exigencia : exigencia.Condicional([.. condicoes.Select(static condicao => Condicao(condicao))]);
        };

    // Cada exigência recebe condições novas: a condição passa a ser da exigência que a declara.
    private static CondicaoGatilho Condicao((string Dado, Operador Operador, string Valor) condicao) =>
        CondicaoGatilho.Criar(0, condicao.Dado, condicao.Operador, JsonSerializer.SerializeToElement(condicao.Valor)).Value!;

    private static string Dispensados(JsonElement aberto) => string.Join("; ", aberto.GetProperty("respostasQueDispensaram").EnumerateArray()
        .Select(static linha => $"{linha.GetProperty("resposta").GetProperty("dadoCodigo").GetString()}{DeQuem(linha)}: "
            + string.Join(", ", linha.GetProperty("documentos").EnumerateArray().Select(static documento => Nome(documento)))));

    private static string Pedidos(JsonElement aberto) => string.Join("; ", aberto.GetProperty("itens").EnumerateArray()
        .Select(static item => $"{Nome(item)} {(item.GetProperty("obrigatoria").GetBoolean() ? "obrigatória" : "facultativa")}")
        .Order(StringComparer.Ordinal));

    // A linha da pessoa candidata fora do grupo não traz a pessoa.
    private static string DeQuem(JsonElement linha) =>
        linha.TryGetProperty("pessoa", out JsonElement pessoa) ? $" {pessoa.GetProperty("ocorrenciaId").GetString()}" : string.Empty;

    private static string? Nome(JsonElement comExigencia) => comExigencia.GetProperty("exigencia").GetProperty("nome").GetString();
}
