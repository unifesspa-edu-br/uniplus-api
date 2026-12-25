namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Quem é a pessoa candidata, no cadastro que a banca abre.</summary>
[Collection(CascadingCollection.Name)]
public sealed class IdentificacaoNoCadastroAbertoEndpointTests(CascadingFixture fixture)
{
    private const string Tipo = "cadastro-da-banca-aberto";

    [Fact(DisplayName = "A análise documental recebe os dois nomes e o CPF completo, e a abertura fica registrada")]
    public async Task Abrir_NaAnaliseDocumental_TrazNomesECpfCompleto()
    {
        await using ArquivosDoCadastroDeTeste cenario =
            await ArquivosDoCadastroDeTeste.CriarComPreAnaliseAsync(fixture, TipoDeBanca.AnaliseDocumental);

        JsonElement aberto = await AbrirAsync(cenario);

        aberto.GetProperty("nomeCivil").GetString().Should().Be(PersonasDeTeste.NomeFernandaDrumond);
        aberto.GetProperty("nomeSocial").GetString().Should().Be(PersonasDeTeste.NomeSocialFernandaDrumond);
        aberto.GetProperty("cpf").GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Valor);
        LeituraPelaRotaDeTeste.Campos(aberto).Should().NotContain("podeRevelarCpf");
    }

    [Theory(DisplayName = "A heteroidentificação e a avaliação biopsicossocial recebem os dois nomes, sem o CPF, e a abertura fica registrada")]
    [InlineData(TipoDeBanca.Heteroidentificacao)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial)]
    public async Task Abrir_NasDemaisBancas_TrazSoOsNomes(TipoDeBanca banca)
    {
        await using ArquivosDoCadastroDeTeste cenario = await ArquivosDoCadastroDeTeste.CriarComPreAnaliseAsync(fixture, banca);

        JsonElement aberto = await AbrirAsync(cenario);

        aberto.GetProperty("nomeCivil").GetString().Should().Be(PersonasDeTeste.NomeFernandaDrumond);
        aberto.GetProperty("nomeSocial").GetString().Should().Be(PersonasDeTeste.NomeSocialFernandaDrumond);
        LeituraPelaRotaDeTeste.Campos(aberto).Should().NotContain("cpf");
        aberto.GetRawText().Should().NotContain("598.363").And.NotContain(PersonasDeTeste.FernandaDrumond.Valor);
    }

    private async Task<JsonElement> AbrirAsync(ArquivosDoCadastroDeTeste cenario)
    {
        CadastroComArquivos cadastro = await cenario.NovoAsync(await cenario.Leitura.HabilitarAsync(), SituacaoDoArquivoDoCandidato.Verificado);
        await cenario.IdentificarAsync(cadastro);
        JsonElement aberto = await cenario.Leitura.CorpoAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro.CadastroId), Tipo);
        new DecisoesDeAcessoRegistradas(fixture).DoAtor(cenario.Leitura.Pessoa.Conta).Where(registro =>
            registro.Permissao == PermissaoSelecao.AvaliacoesConsultar.Codigo && registro.InscricaoId == cadastro.InscricaoId
            && registro.Resultado == ResultadoDoAcesso.Permitido).Should().NotBeEmpty();
        return aberto;
    }
}
