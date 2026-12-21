namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.InscricoesDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Services.ListagemDeInscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.ListagemDeInscricoesDeTeste;

public sealed class ProtecaoDoNomeNaListaDeInscricoesTests
{
    private readonly ListagemDeInscricoesDeTeste _cenario = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VersaoForaDaDecisao_OmiteNomeAntesDaLeitura(bool permiteNome)
    {
        (VersaoConfiguracao Versao, Result<EnvelopeReidratado> Envelope) primeira = VersoesDoNomeDeTeste.VersaoComNome("IDENTIFICADOR", VersoesDoNomeDeTeste.Hipotese);
        (VersaoConfiguracao Versao, Result<EnvelopeReidratado> Envelope) segunda = VersoesDoNomeDeTeste.VersaoComNome("PESSOAL", VersoesDoNomeDeTeste.Hipotese);
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = VersoesDoNomeDeTeste.Processo(ProcessoId, primeira, segunda);
        DecisoesDeAcessoDeTeste persona = permiteNome
            ? new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosIdentificadoresConsultar)
            : new("diogo.souza", PermissaoSelecao.InscricoesConsultar);
        _cenario.Paginar([Resumo(1)]);
        await _cenario.Listar(persona, processos, codecs);
        NSubstitute.Core.ICall chamada = _cenario.Inscricoes.ReceivedCalls().Single(c => c.GetMethodInfo().Name == "ListarEnviadasDoProcessoAsync");
        DadosPessoaisLidosNaListagem leitura = (DadosPessoaisLidosNaListagem)chamada.GetArguments()[5]!;
        leitura.VersoesDoNome.Should().BeEquivalentTo(permiteNome ? new[] { primeira.Versao.Id, segunda.Versao.Id } : []);
    }

    [Fact(DisplayName = "Se o processo congelou o nome como sensível, dados pessoais não bastam para ver o nome")]
    public async Task NomeCongeladoComoSensivel_NaoSaiComDadosPessoais()
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = ProcessoComDadosDoNome(("NOME", "SENSIVEL"));
        DecisoesDeAcessoDeTeste diogo = new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPessoaisConsultar);
        _cenario.Paginar([Resumo(1)]);

        ListarInscricoesDoProcessoResult resultado = await _cenario.Listar(diogo, processos, codecs);

        resultado.Items.Single().Nome.Should().BeNull();
    }

    [Theory(DisplayName = "Fernanda, que usa o nome social Ariel Drumond, pessoal mesmo com o civil público: a avaliação cega não recebe nome algum, e dados pessoais recebem o nome social escolhido pela leitura")]
    [InlineData(false, null)]
    [InlineData(true, "Ariel Drumond")]
    public async Task NomeSocialPessoal_SaiSoComDadosPessoais(bool comDadosPessoais, string? esperado)
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = ProcessoComDadosDoNome(
            ("NOME", "PUBLICO"), ("NOME_SOCIAL", "PESSOAL"));
        DecisoesDeAcessoDeTeste persona = comDadosPessoais
            ? new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPublicosConsultar, PermissaoSelecao.DadosPessoaisConsultar)
            : new("leandro.viana", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPublicosConsultar);
        _cenario.PaginarComNomeLido("Ariel Drumond");

        ListarInscricoesDoProcessoResult resultado = await _cenario.Listar(persona, processos, codecs);

        resultado.Items.Single().Nome?.Valor.Should().Be(esperado);
        JsonSerializer.Serialize(resultado.Items).Should().NotContain(PersonasDeTeste.NomeFernandaDrumond);
        await _cenario.LeuAPaginaAsync(comDadosPessoais, false);
    }

    [Fact(DisplayName = "Se o processo congelou o nome como interno, a linha que exibe o CPF registra a decisão do identificador")]
    public async Task NomeCongeladoComoInterno_RegistraDadosPessoais()
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = ProcessoComDadosDoNome(("NOME", "INTERNO"));
        DecisoesDeAcessoDeTeste diogo = new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosInternosConsultar, PermissaoSelecao.DadosIdentificadoresConsultar);
        _cenario.Paginar([Resumo(1)]);

        await _cenario.Listar(diogo, processos, codecs);

        await diogo.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(d => d.Registro.Permissao == CodigoIdentificadores),
            ResourceTiposSelecao.Inscricao, Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Nome congelado como sensível com a base legal congelada sai para quem tem dados sensíveis, e o repositório é chamado para lê-lo")]
    public async Task NomeSensivelComBaseLegal_SaiComDadosSensiveis()
    {
        (VersaoConfiguracao Versao, Result<EnvelopeReidratado> Envelope) versao = VersoesDoNomeDeTeste.VersaoComNome("SENSIVEL", VersoesDoNomeDeTeste.Hipotese);
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = VersoesDoNomeDeTeste.Processo(ProcessoId, versao);
        DecisoesDeAcessoDeTeste persona = new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosSensiveisConsultar);
        _cenario.Paginar([Resumo(1)]);

        ListarInscricoesDoProcessoResult resultado = await _cenario.Listar(persona, processos, codecs);

        resultado.Items.Single().Nome!.Valor.Should().Be(PersonasDeTeste.NomeFernandaDrumond);
        await _cenario.Inscricoes.Received(1).ListarEnviadasDoProcessoAsync(
            ProcessoId, null, null, 100, PaginationDirection.Next, Arg.Is<DadosPessoaisLidosNaListagem>(d => d.Nome == true && d.Cpf == false && d.VersoesDoNome != null && d.VersoesDoNome.Count == 1 && d.VersoesDoNome.Contains(versao.Versao.Id)), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Nome sensível sem versão resolvida não tem base legal: não sai, não é lido nem registra dados sensíveis, ainda que a pessoa os tenha")]
    public async Task NomeSensivelSemBaseLegal_NaoSaiNemELido()
    {
        IProcessoSeletivoRepository semVersoes = ProcessoSemVersoes();
        DecisoesDeAcessoDeTeste persona = new(
            "diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosSensiveisConsultar, PermissaoSelecao.DadosIdentificadoresConsultar);
        _cenario.Paginar([Resumo(1)]);

        ListarInscricoesDoProcessoResult resultado = await _cenario.Listar(persona, semVersoes, _cenario.Codecs);

        resultado.Items.Single().Nome.Should().BeNull();
        await _cenario.Inscricoes.Received(1).ListarEnviadasDoProcessoAsync(
            ProcessoId, null, null, 100, PaginationDirection.Next, Arg.Is<DadosPessoaisLidosNaListagem>(d => d.Nome == false && d.Cpf == true && d.VersoesDoNome != null && (false || !d.VersoesDoNome.Any())), Arg.Any<CancellationToken>());
        await persona.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(d => d.Registro.Permissao == CodigoIdentificadores),
            ResourceTiposSelecao.Inscricao, Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Quem só pode revelar não lê o nome identificador nem registra revelação")]
    public async Task NomeIdentificador_SoRevelar_NaoSaiNemRegistraRevelacao()
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = ProcessoComDadosDoNome(("NOME", "IDENTIFICADOR"));
        DecisoesDeAcessoDeTeste persona = new(
            "diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosIdentificadoresRevelar, PermissaoSelecao.DadosPessoaisConsultar);
        _cenario.Paginar([Resumo(1)]);

        ListarInscricoesDoProcessoResult resultado = await _cenario.Listar(persona, processos, codecs);

        resultado.Items.Single().Nome.Should().BeNull();
        await _cenario.Inscricoes.Received(1).ListarEnviadasDoProcessoAsync(
            ProcessoId, null, null, 100, PaginationDirection.Next, Arg.Is<DadosPessoaisLidosNaListagem>(d => d.Nome == false && d.Cpf == false && d.VersoesDoNome != null && (false || !d.VersoesDoNome.Any())), Arg.Any<CancellationToken>());
        await persona.Verificador.DidNotReceive().RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(d => d.Registro.Permissao == CodigoRevelar),
            Arg.Any<string>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Consultar identificadores devolve nome completo e CPF mascarado com um registro")]
    public async Task NomeIdentificador_Consultar_DevolveNomeECpfMascaradoComUmRegistro()
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = ProcessoComDadosDoNome(("NOME", "IDENTIFICADOR"));
        DecisoesDeAcessoDeTeste persona = new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosIdentificadoresConsultar);
        _cenario.Paginar([Resumo(1)]);
        ListarInscricoesDoProcessoResult resultado = await _cenario.Listar(persona, processos, codecs);
        resultado.Items.Single().Nome?.Valor.Should().Be(PersonasDeTeste.NomeFernandaDrumond);
        resultado.Items.Single().Cpf?.Valor.Should().Be(PersonasDeTeste.FernandaDrumond.Mascarado);
        await _cenario.LeuAPaginaAsync(true, true);
        await persona.RegistrouCadaInscricaoComAsync(CodigoIdentificadores);
    }

    [Fact(DisplayName = "Sem permissão de dados o nome identificador não é lido")]
    public async Task NomeIdentificador_SemPermissao_OmiteENaoLe()
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = ProcessoComDadosDoNome(("NOME", "IDENTIFICADOR"));
        DecisoesDeAcessoDeTeste persona = new("diogo.souza", PermissaoSelecao.InscricoesConsultar);
        _cenario.Paginar([Resumo(1)]);
        (await _cenario.Listar(persona, processos, codecs)).Items.Single().Nome.Should().BeNull();
        await _cenario.LeuAPaginaAsync(false, false);
    }

    [Theory(DisplayName = "Versões pessoal e identificador exigem consulta de identificadores para o nome")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VersoesMistas_IdentificadorEPessoal_ExigemIdentificadores(bool identificador)
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = VersoesDoNomeDeTeste.Processo(ProcessoId,
            VersoesDoNomeDeTeste.VersaoComNome("PESSOAL", VersoesDoNomeDeTeste.Hipotese),
            VersoesDoNomeDeTeste.VersaoComNome("IDENTIFICADOR", VersoesDoNomeDeTeste.Hipotese));
        DecisoesDeAcessoDeTeste persona = identificador
            ? new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosIdentificadoresConsultar)
            : new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPessoaisConsultar);
        _cenario.Paginar([Resumo(1)]);
        (await _cenario.Listar(persona, processos, codecs)).Items.Single().Nome?.Valor.Should().Be(identificador ? PersonasDeTeste.NomeFernandaDrumond : null);
        await _cenario.LeuAPaginaAsync(identificador, identificador);
    }

    [Fact(DisplayName = "Processo sem versão que se resolva trata o nome como sensível")]
    public async Task SemVersao_NomeVaiComoSensivel()
    {
        IProcessoSeletivoRepository semVersoes = Substitute.For<IProcessoSeletivoRepository>();
        semVersoes.ObterUnidadeENomeAsync(ProcessoId, Arg.Any<CancellationToken>())
            .Returns(new UnidadeENomeDoProcesso(DecisoesDeAcessoDeTeste.UnidadeDona, "PSR 2027"));
        semVersoes.ObterVersoesAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns([]);
        DecisoesDeAcessoDeTeste diogo = new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPessoaisConsultar);
        _cenario.Paginar([Resumo(1)]);

        ListarInscricoesDoProcessoResult resultado = await _cenario.Listar(diogo, semVersoes, _cenario.Codecs);

        resultado.Items.Single().Nome.Should().BeNull();
    }

    [Fact(DisplayName = "Versões mistas (pessoal e sensível com base legal): pede o par sensível, o nome sai e o registro por inscrição é o da classe mais alta")]
    public async Task VersoesMistas_PedemOParSensivelERegistramAClasseMaisAlta()
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = VersoesDoNomeDeTeste.Processo(
            ProcessoId,
            VersoesDoNomeDeTeste.VersaoComNome("PESSOAL", VersoesDoNomeDeTeste.Hipotese),
            VersoesDoNomeDeTeste.VersaoComNome("SENSIVEL", VersoesDoNomeDeTeste.Hipotese));
        DecisoesDeAcessoDeTeste persona = new(
            "diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosSensiveisConsultar, PermissaoSelecao.DadosIdentificadoresConsultar);
        _cenario.Paginar([Resumo(1)]);

        ListarInscricoesDoProcessoResult resultado = await _cenario.Listar(persona, processos, codecs);

        resultado.Items.Single().Nome!.Valor.Should().Be(PersonasDeTeste.NomeFernandaDrumond);
        resultado.Items.Single().Cpf!.Valor.Should().Be(PersonasDeTeste.FernandaDrumond.Mascarado);
        await persona.AvaliouAsync(CodigoSensiveis);
        await persona.RegistrouCadaInscricaoComAsync(CodigoSensiveis);
    }

    [Fact(DisplayName = "Versão ilegível ao lado de uma legível: o par sensível não é pedido, o nome não sai e o registro por inscrição é o do identificador")]
    public async Task VersaoIlegivel_NaoPedeOParSensivelNemSaiONome()
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = VersoesDoNomeDeTeste.Processo(
            ProcessoId, VersoesDoNomeDeTeste.VersaoComNome("PESSOAL", VersoesDoNomeDeTeste.Hipotese), VersoesDoNomeDeTeste.VersaoIlegivel());
        DecisoesDeAcessoDeTeste persona = new(
            "diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosSensiveisConsultar, PermissaoSelecao.DadosIdentificadoresConsultar);
        _cenario.Paginar([Resumo(1)]);

        ListarInscricoesDoProcessoResult resultado = await _cenario.Listar(persona, processos, codecs);

        resultado.Items.Single().Nome.Should().BeNull();
        await persona.Verificador.DidNotReceive().AvaliarAsync(
            Arg.Is<PermissionRequirement>(r => r.Permissao == CodigoSensiveis), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
        await persona.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(d => d.Registro.Permissao == CodigoIdentificadores),
            ResourceTiposSelecao.Inscricao, Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Nome pessoal: pede só os pares do DTO, o nome sai com dados pessoais e o registro por inscrição é o de dados pessoais")]
    public async Task NomePessoal_PedeSoOsParesDoDto()
    {
        DecisoesDeAcessoDeTeste persona = new(
            "diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosSensiveisConsultar, PermissaoSelecao.DadosPessoaisConsultar);
        _cenario.Paginar([Resumo(1)]);

        ListarInscricoesDoProcessoResult resultado = await _cenario.Listar(persona);

        resultado.Items.Single().Nome!.Valor.Should().Be(PersonasDeTeste.NomeFernandaDrumond);
        await persona.Verificador.DidNotReceive().AvaliarAsync(
            Arg.Is<PermissionRequirement>(r => r.Permissao == CodigoSensiveis), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
        await persona.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(d => d.Registro.Permissao == CodigoPessoais),
            ResourceTiposSelecao.Inscricao, Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
    }

}
