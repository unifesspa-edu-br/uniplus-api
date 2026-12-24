namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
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
        await IdentificarAsync(cenario, cadastro.InscricaoId);
        JsonElement aberto = await cenario.Leitura.CorpoAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro.CadastroId), Tipo);
        new DecisoesDeAcessoRegistradas(fixture).DoAtor(cenario.Leitura.Pessoa.Conta).Where(registro =>
            registro.Permissao == PermissaoSelecao.AvaliacoesConsultar.Codigo && registro.InscricaoId == cadastro.InscricaoId
            && registro.Resultado == ResultadoDoAcesso.Permitido).Should().NotBeEmpty();
        return aberto;
    }

    // Os valores vão na coluna de texto, sem cifra, que a leitura aceita: o teste é sobre o que a banca recebe, não sobre a decifragem.
    private static async Task IdentificarAsync(ArquivosDoCadastroDeTeste cenario, Guid inscricao)
    {
        UniPlusDbContext contexto = cenario.Leitura.Cenario.Designacoes.Contexto;
        Guid envio = await contexto.PreenchimentosDoFormulario.Where(preenchimento => preenchimento.InscricaoId == inscricao)
            .Select(static preenchimento => preenchimento.Id).SingleAsync();
        RespostaDaInscricaoRecord prefere = Resposta(inscricao, envio, "DESEJA_NOME_SOCIAL", TipoDoValorDeResposta.SimOuNao);
        prefere.ValorSimOuNao = true;
        contexto.RespostasDaInscricao.AddRange(prefere, Texto(inscricao, envio, "NOME", PersonasDeTeste.NomeFernandaDrumond),
            Texto(inscricao, envio, "NOME_SOCIAL", PersonasDeTeste.NomeSocialFernandaDrumond),
            Texto(inscricao, envio, "CPF", PersonasDeTeste.FernandaDrumond.Valor));
        await contexto.SaveChangesAsync();
    }

    private static RespostaDaInscricaoRecord Texto(Guid inscricao, Guid envio, string dado, string valor)
    {
        RespostaDaInscricaoRecord resposta = Resposta(inscricao, envio, dado, TipoDoValorDeResposta.Texto);
        resposta.ValorTexto = valor;
        return resposta;
    }

    private static RespostaDaInscricaoRecord Resposta(Guid inscricao, Guid envio, string dado, TipoDoValorDeResposta tipo) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao,
        PreenchimentoId = envio,
        DadoCodigo = dado,
        Origem = OrigemDaResposta.Informada,
        Tipo = tipo,
    };
}
