# EV-03: Consolidado de archivos .csproj (comprobacion de conformidad 4.3)

Fecha: 2026-11-29
Fuente: archivos .csproj bajo src/

---

## ReversiGameSystem.Server.Domain.csproj
Ruta: `src\ReversiGameSystem.Server.Domain\ReversiGameSystem.Server.Domain.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net472</TargetFramework>
    <LangVersion>10.0</LangVersion>
    <Nullable>enable</Nullable>
    <RootNamespace>ReversiGameSystem.Server.Domain</RootNamespace>
    <AssemblyName>ReversiGameSystem.Server.Domain</AssemblyName>
    <ProjectGuid>{26E704F1-4360-44FB-A725-C5FC02E03B2C}</ProjectGuid>
    <IsTestProject>false</IsTestProject>
  </PropertyGroup>
</Project>
```

---

## ReversiGameSystem.Server.Application.csproj
Ruta: `src\ReversiGameSystem.Server.Application\ReversiGameSystem.Server.Application.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net472</TargetFramework>
    <LangVersion>10.0</LangVersion>
    <Nullable>enable</Nullable>
    <RootNamespace>ReversiGameSystem.Server.Application</RootNamespace>
    <AssemblyName>ReversiGameSystem.Server.Application</AssemblyName>
    <ProjectGuid>{FE67E273-7E6A-4640-B804-37DD43ACCB7A}</ProjectGuid>
    <IsTestProject>false</IsTestProject>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.Extensions.Logging.Abstractions" Version="10.0.13" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\ReversiGameSystem.Server.Domain\ReversiGameSystem.Server.Domain.csproj" />
  </ItemGroup>
</Project>
```

---

## ReversiGameSystem.Server.Contracts.csproj
Ruta: `src\ReversiGameSystem.Server.Contracts\ReversiGameSystem.Server.Contracts.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net472</TargetFramework>
    <LangVersion>10.0</LangVersion>
    <Nullable>enable</Nullable>
    <RootNamespace>ReversiGameSystem.Server.Contracts</RootNamespace>
    <AssemblyName>ReversiGameSystem.Server.Contracts</AssemblyName>
    <ProjectGuid>{6F4D29A7-9D88-4D63-B105-8109BD78169A}</ProjectGuid>
    <IsTestProject>false</IsTestProject>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="System.Runtime.Serialization" />
    <Reference Include="System.ServiceModel" />
  </ItemGroup>
</Project>
```

---

## ReversiGameSystem.Server.Persistence.csproj
Ruta: `src\ReversiGameSystem.Server.Persistence\ReversiGameSystem.Server.Persistence.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net472</TargetFramework>
    <LangVersion>10.0</LangVersion>
    <Nullable>enable</Nullable>
    <RootNamespace>ReversiGameSystem.Server.Persistence</RootNamespace>
    <AssemblyName>ReversiGameSystem.Server.Persistence</AssemblyName>
    <ProjectGuid>{C0D97A3D-3CA3-45B0-89F9-E92230FBECDF}</ProjectGuid>
    <IsTestProject>false</IsTestProject>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="System.ComponentModel.DataAnnotations" />
    <Reference Include="System.Data" />
    <Reference Include="System.Drawing" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.Extensions.Logging.Abstractions" Version="10.0.13" />
    <PackageReference Include="EntityFramework" Version="6.5.2"
                      ExcludeAssets="build;buildTransitive" />
    <PackageReference Include="MailKit" Version="4.17.0" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\ReversiGameSystem.Server.Application\ReversiGameSystem.Server.Application.csproj" />
  </ItemGroup>
  <ItemGroup>
    <EmbeddedResource Include="Mail\Templates\*.html">
      <WithCulture>false</WithCulture>
    </EmbeddedResource>
  </ItemGroup>
  <ItemGroup>
    <Compile Update="Model\Account.cs;Model\AccountSettings.cs;Model\ChatMessage.cs;Model\ChatMute.cs;Model\ChatViolation.cs;Model\Friendship.cs;Model\GameMatch.cs;Model\GameMove.cs;Model\MatchParticipant.cs;Model\ModerationPattern.cs;Model\ModerationRule.cs;Model\SupportedLocale.cs;Model\VerificationCode.cs">
      <DependentUpon>Database_model.tt</DependentUpon>
    </Compile>
    <Compile Update="Model\Database_model.Context.cs">
      <AutoGen>True</AutoGen>
      <DesignTime>True</DesignTime>
      <DependentUpon>Database_model.Context.tt</DependentUpon>
    </Compile>
    <Compile Update="Model\Database_model.cs">
      <AutoGen>True</AutoGen>
      <DesignTime>True</DesignTime>
      <DependentUpon>Database_model.tt</DependentUpon>
    </Compile>
    <Compile Update="Model\Database_model.Designer.cs">
      <AutoGen>True</AutoGen>
      <DesignTime>True</DesignTime>
      <DependentUpon>Database_model.edmx</DependentUpon>
    </Compile>
    <None Update="Model\Database_model.edmx">
      <Generator>EntityModelCodeGenerator</Generator>
      <LastGenOutput>Database_model.Designer.cs</LastGenOutput>
    </None>
    <None Update="Model\Database_model.edmx.diagram">
      <DependentUpon>Database_model.edmx</DependentUpon>
    </None>
    <None Remove="Model\Database_model.Context.tt" />
    <Content Include="Model\Database_model.Context.tt">
      <Generator>TextTemplatingFileGenerator</Generator>
      <CustomToolNamespace>ReversiGameSystem.Server.Persistence.Model</CustomToolNamespace>
      <DependentUpon>Database_model.edmx</DependentUpon>
      <LastGenOutput>Database_model.Context.cs</LastGenOutput>
    </Content>
    <None Remove="Model\Database_model.tt" />
    <Content Include="Model\Database_model.tt">
      <Generator>TextTemplatingFileGenerator</Generator>
      <CustomToolNamespace>ReversiGameSystem.Server.Persistence.Model</CustomToolNamespace>
      <DependentUpon>Database_model.edmx</DependentUpon>
      <LastGenOutput>Database_model.cs</LastGenOutput>
    </Content>
    <None Include="..\..\.env.example" Link=".env.example" />
  </ItemGroup>
  <ItemGroup>
    <Service Include="{508349b6-6b84-4df5-91f0-309beebad82d}" />
  </ItemGroup>
  <!-- Extract from the authoritative model with portable tasks, before resource discovery. -->
  <Target Name="ExtractModelResources"
          Inputs="Model\Database_model.edmx"
          Outputs="$(IntermediateOutputPath)ModelMetadata\Database_model.csdl;$(IntermediateOutputPath)ModelMetadata\Database_model.ssdl;$(IntermediateOutputPath)ModelMetadata\Database_model.msl">
    <MakeDir Directories="$(IntermediateOutputPath)ModelMetadata" />
    <XmlPeek XmlInputPath="Model\Database_model.edmx"
             Namespaces="&lt;Namespace Prefix='edmx' Uri='http://schemas.microsoft.com/ado/2009/11/edmx' /&gt;"
             Query="/edmx:Edmx/edmx:Runtime/edmx:ConceptualModels/*">
      <Output TaskParameter="Result" ItemName="ConceptualModelResource" />
    </XmlPeek>
    <XmlPeek XmlInputPath="Model\Database_model.edmx"
             Namespaces="&lt;Namespace Prefix='edmx' Uri='http://schemas.microsoft.com/ado/2009/11/edmx' /&gt;"
             Query="/edmx:Edmx/edmx:Runtime/edmx:StorageModels/*">
      <Output TaskParameter="Result" ItemName="StorageModelResource" />
    </XmlPeek>
    <XmlPeek XmlInputPath="Model\Database_model.edmx"
             Namespaces="&lt;Namespace Prefix='edmx' Uri='http://schemas.microsoft.com/ado/2009/11/edmx' /&gt;"
             Query="/edmx:Edmx/edmx:Runtime/edmx:Mappings/*">
      <Output TaskParameter="Result" ItemName="MappingModelResource" />
    </XmlPeek>
    <WriteLinesToFile File="$(IntermediateOutputPath)ModelMetadata\Database_model.csdl"
                      Lines="@(ConceptualModelResource)" Overwrite="true" Encoding="UTF-8" />
    <WriteLinesToFile File="$(IntermediateOutputPath)ModelMetadata\Database_model.ssdl"
                      Lines="@(StorageModelResource)" Overwrite="true" Encoding="UTF-8" />
    <WriteLinesToFile File="$(IntermediateOutputPath)ModelMetadata\Database_model.msl"
                      Lines="@(MappingModelResource)" Overwrite="true" Encoding="UTF-8" />
  </Target>
  <Target Name="IncludeModelResources" BeforeTargets="AssignTargetPaths"
          DependsOnTargets="ExtractModelResources">
    <ItemGroup>
      <EmbeddedResource Include="$(IntermediateOutputPath)ModelMetadata\Database_model.csdl"
                        LogicalName="Model.Database_model.csdl" />
      <EmbeddedResource Include="$(IntermediateOutputPath)ModelMetadata\Database_model.ssdl"
                        LogicalName="Model.Database_model.ssdl" />
      <EmbeddedResource Include="$(IntermediateOutputPath)ModelMetadata\Database_model.msl"
                        LogicalName="Model.Database_model.msl" />
      <FileWrites Include="$(IntermediateOutputPath)ModelMetadata\Database_model.*" />
    </ItemGroup>
  </Target>
</Project>
```

---

## ReversiGameSystem.Server.ServiceApi.csproj
Ruta: `src\ReversiGameSystem.Server.ServiceApi\ReversiGameSystem.Server.ServiceApi.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net472</TargetFramework>
    <LangVersion>10.0</LangVersion>
    <Nullable>enable</Nullable>
    <RootNamespace>ReversiGameSystem.Server.ServiceApi</RootNamespace>
    <AssemblyName>ReversiGameSystem.Server.ServiceApi</AssemblyName>
    <ProjectGuid>{B76B74F7-1B77-4B5D-A6F3-5F97E4B43D61}</ProjectGuid>
    <IsTestProject>false</IsTestProject>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="System.ServiceModel" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.Extensions.Logging.Abstractions"
                      Version="10.0.13" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference
      Include="..\ReversiGameSystem.Server.Application\*.csproj" />
    <ProjectReference
      Include="..\ReversiGameSystem.Server.Contracts\*.csproj" />
  </ItemGroup>
</Project>
```

---

## ReversiGameSystem.Server.Host.csproj
Ruta: `src\ReversiGameSystem.Server.Host\ReversiGameSystem.Server.Host.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net472</TargetFramework>
    <OutputType>Exe</OutputType>
    <LangVersion>10.0</LangVersion>
    <Nullable>enable</Nullable>
    <RootNamespace>ReversiGameSystem.Server.Host</RootNamespace>
    <AssemblyName>ReversiGameSystem.Server.Host</AssemblyName>
    <ProjectGuid>{67AF14C2-A7DF-4B33-8300-56933C75D88C}</ProjectGuid>
    <AutoGenerateBindingRedirects>true</AutoGenerateBindingRedirects>
    <GenerateBindingRedirectsOutputType>true</GenerateBindingRedirectsOutputType>
    <IsTestProject>false</IsTestProject>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\ReversiGameSystem.Server.Application\ReversiGameSystem.Server.Application.csproj" />
    <ProjectReference Include="..\ReversiGameSystem.Server.Contracts\ReversiGameSystem.Server.Contracts.csproj" />
    <ProjectReference Include="..\ReversiGameSystem.Server.Persistence\ReversiGameSystem.Server.Persistence.csproj" />
    <ProjectReference Include="..\ReversiGameSystem.Server.ServiceApi\ReversiGameSystem.Server.ServiceApi.csproj" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.Extensions.Logging.Console"
                      Version="10.0.13" />
    <PackageReference Include="Serilog.Extensions.Logging"
                      Version="10.0.0" />
    <PackageReference Include="Serilog.Sinks.File"
                      Version="7.0.0" />
  </ItemGroup>
  <ItemGroup>
    <Reference Include="System.ServiceModel" />
  </ItemGroup>
</Project>
```

---

## ReversiGameSystem.Client.Validation.csproj
Ruta: `src\ReversiGameSystem.Client.Validation\ReversiGameSystem.Client.Validation.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net472</TargetFramework>
    <LangVersion>10.0</LangVersion>
    <Nullable>enable</Nullable>
    <ProjectGuid>{A9C4A934-99C2-4D12-B962-35EE514AAE46}</ProjectGuid>
    <RootNamespace>ReversiGameSystem</RootNamespace>
    <AssemblyName>ReversiGameSystem.Client.Validation</AssemblyName>
    <IsTestProject>false</IsTestProject>
  </PropertyGroup>
</Project>
```

---

## ReversiGameSystem.Client.Communication.csproj
Ruta: `src\ReversiGameSystem.Client.Communication\ReversiGameSystem.Client.Communication.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net472</TargetFramework>
    <LangVersion>10.0</LangVersion>
    <Nullable>enable</Nullable>
    <ProjectGuid>{2E1CF20A-62D8-486F-B09B-4B19889FA8D4}</ProjectGuid>
    <RootNamespace>ReversiGameSystem</RootNamespace>
    <AssemblyName>ReversiGameSystem.Client.Communication</AssemblyName>
    <NoWarn>$(NoWarn);CS1591</NoWarn>
    <IsTestProject>false</IsTestProject>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="System.Configuration" />
    <Reference Include="System.Runtime.Serialization" />
    <Reference Include="System.ServiceModel" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.Extensions.Logging.Debug"
                      Version="10.0.13" />
  </ItemGroup>
</Project>
```

---

## ReversiGameSystem.Client.Presentation.csproj
Ruta: `src\ReversiGameSystem.Client.Presentation\ReversiGameSystem.Client.Presentation.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net472</TargetFramework>
    <UseWPF>true</UseWPF>
    <LangVersion>10.0</LangVersion>
    <Nullable>enable</Nullable>
    <ProjectGuid>{CB6D4E9A-855B-41D1-BA1D-38330A1DD21C}</ProjectGuid>
    <RootNamespace>ReversiGameSystem</RootNamespace>
    <AssemblyName>ReversiGameSystem.Client.Presentation</AssemblyName>
    <GenerateAssemblyInfo>false</GenerateAssemblyInfo>
    <AutoGenerateBindingRedirects>true</AutoGenerateBindingRedirects>
    <IsTestProject>false</IsTestProject>
    <GenerateBindingRedirectsOutputType>true</GenerateBindingRedirectsOutputType>
    <Deterministic>true</Deterministic>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="System.Configuration" />
    <Reference Include="System.Runtime.Serialization" />
    <Reference Include="System.ServiceModel" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\ReversiGameSystem.Client.Communication\ReversiGameSystem.Client.Communication.csproj" />
    <ProjectReference Include="..\ReversiGameSystem.Client.Validation\ReversiGameSystem.Client.Validation.csproj" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.Extensions.Logging.Debug"
                      Version="10.0.13" />
  </ItemGroup>
  <ItemGroup>
    <None Remove="Assets\Images\*.png" />
    <Resource Include="Assets\Images\*.png" />
  </ItemGroup>
</Project>
```

